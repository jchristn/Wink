import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatRelativeTime, formatTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import ConfirmModal from '../components/ConfirmModal';
import { Notice } from '../components/States';
import AlertDeviceModal from '../components/AlertDeviceModal';
import { CamerasCell } from '../components/AlertChoices';
import { JsonViewerModal } from '../components/JsonViewer';
import useCameras from '../hooks/useCameras';
import useAlertTest from '../hooks/useAlertTest';
import useRemote from '../hooks/useRemote';
import { describeError } from '../utils/errors';
import { PLATFORMS, clockDate, deviceStatus, lastFailureReason, relayReady } from '../utils/alerts';

/**
 * The status of a phone: receiving, paused until a time, failing with the reason, cut off from the relay, or no longer
 * usable. `relay` is the relay status, or null when it is not known.
 */
export function DeviceStatus({ device, relay = null }) {
  const { t, locale } = useLocale();
  const { state, tone } = deviceStatus(device, Date.now(), relay);
  const reason = lastFailureReason(t, locale, device);
  if (state === 'paused') return <StatusBadge tone={tone} label={t('alerts.status.pausedUntil', { time: formatDateTime(device.PausedUntilUtc, locale, { dateStyle: 'short', timeStyle: 'short' }) })} />;
  if (state === 'failing') {
    return (
      <span className="alert-status">
        <StatusBadge tone={tone} label={t('alerts.status.failing')} />
        {reason ? (
          <span className="alert-reason" title={device.LastFailure && device.LastFailure !== reason ? device.LastFailure : reason}>
            {reason}
          </span>
        ) : null}
      </span>
    );
  }
  return <StatusBadge tone={tone} label={t('alerts.status.' + state)} />;
}

/** Quiet hours as "22:00 to 07:00" in this language, or None. */
export function quietText(t, locale, start, end) {
  if (start === null || start === undefined || end === null || end === undefined) return t('common.none');
  const fmt = (m) => formatTime(clockDate(m), locale, { timeStyle: 'short', timeZone: 'UTC' });
  return t('alerts.quietRange', { from: fmt(start), to: fmt(end) });
}

/** Phones that get alerts through the Wink app: who has them, which cameras, and whether the last alert arrived. */
function AlertPhonesView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const { cameras } = useCameras();
  const [version, setVersion] = useState(0);
  const [open, setOpen] = useState(null);
  const [json, setJson] = useState(null);
  const [doomed, setDoomed] = useState(null);
  const [removeError, setRemoveError] = useState(null);
  const relay = useRemote(() => apiClient.getRelayStatus(), [apiClient, version]);
  const reload = () => setVersion((v) => v + 1);
  const test = useAlertTest((device) => apiClient.testNotificationDevice(device.Id), reload);
  const relayStatus = relay.data || null;

  const remove = async () => {
    try {
      await apiClient.removeNotificationDevice(doomed.Id);
      setDoomed(null);
      notify('success', 'alerts.phones.removed', { name: doomed.Name });
      reload();
    } catch (err) {
      setRemoveError(describeError(t, err));
    }
  };

  return (
    <ResourceView
      collection="notifications/devices"
      title={t('alerts.phones.title')}
      summary={t('alerts.phones.summary')}
      operations={{ remove: true }}
      refresh={30}
      version={version}
      onOpen={setOpen}
      deleteLabel={t('alerts.phones.remove')}
      deleteMessage={t('alerts.phones.removeHelp')}
      emptyTitle={t('alerts.phones.emptyTitle')}
      emptyMessage={t('alerts.phones.emptyMessage')}
      notice={
        relayStatus && !relayReady(relayStatus) ? (
          <Notice tone="warning" icon="alert" actions={<Link to="/dashboard/settings#notifications">{t('alerts.phones.relaySettings')}</Link>}>
            {relayStatus.Enabled ? t('alerts.phones.relayNotRegistered') : t('alerts.phones.relayOff')}
          </Notice>
        ) : null
      }
      filters={[
        { name: 'platform', label: t('alerts.phones.platform'), options: PLATFORMS.map((p) => ({ value: p, label: t('alerts.platforms.' + p) })) },
        {
          name: 'active',
          label: t('status.active'),
          options: [
            { value: 'true', label: t('common.yes') },
            { value: 'false', label: t('common.no') }
          ]
        }
      ]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (d) => <strong>{d.Name}</strong> },
        { key: 'UserName', label: t('alerts.phones.person'), render: (d) => d.UserName || '' },
        { key: 'Platform', label: t('alerts.phones.platform'), nowrap: true, render: (d) => t('alerts.platforms.' + d.Platform) },
        { key: 'cameras', label: t('alerts.cameras'), nowrap: true, render: (d) => <CamerasCell target={d} kind="device" /> },
        { key: 'quiet', label: t('alerts.phones.quietHours'), nowrap: true, render: (d) => quietText(t, locale, d.QuietStartMinute, d.QuietEndMinute) },
        {
          key: 'LastDeliveredUtc',
          label: t('alerts.lastAlert'),
          nowrap: true,
          render: (d) => (d.LastDeliveredUtc ? <span title={formatDateTime(d.LastDeliveredUtc, locale)}>{formatRelativeTime(d.LastDeliveredUtc, locale)}</span> : t('common.never'))
        },
        { key: 'status', label: t('alerts.status.title'), render: (d) => <DeviceStatus device={d} relay={relayStatus} /> },
        { key: 'AppVersion', label: t('alerts.phones.appVersion'), defaultHidden: true, render: (d) => d.AppVersion || '' },
        { key: 'TokenLastFour', label: t('alerts.phones.token'), defaultHidden: true, mono: true, render: (d) => (d.TokenLastFour ? t('alerts.phones.tokenEnds', { last4: d.TokenLastFour }) : '') }
      ]}
      extraActions={(d) => [
        { id: 'open', label: t('form.edit'), icon: 'edit', onClick: () => setOpen(d) },
        { id: 'test', label: t('alerts.test'), icon: 'zap', disabled: !d.Active, onClick: () => test(d) }
      ]}
    >
      <AlertDeviceModal
        device={open}
        cameras={cameras}
        onClose={() => setOpen(null)}
        onSaved={() => {
          setOpen(null);
          reload();
        }}
        onTest={test}
        onJson={setJson}
        onRemove={(d) => {
          setOpen(null);
          setRemoveError(null);
          setDoomed(d);
        }}
      />
      <JsonViewerModal open={!!json} onClose={() => setJson(null)} title={t('alerts.phones.title')} subtitle={json && json.Id} value={json} filename={json ? json.Id + '.json' : null} />
      <ConfirmModal
        open={!!doomed}
        danger
        title={t('alerts.phones.remove')}
        message={doomed ? t('form.deleteOne', { name: doomed.Name }) : ''}
        detail={t('alerts.phones.removeHelp')}
        confirmLabel={t('alerts.phones.remove')}
        error={removeError}
        onCancel={() => setDoomed(null)}
        onConfirm={remove}
      />
    </ResourceView>
  );
}

export default AlertPhonesView;
