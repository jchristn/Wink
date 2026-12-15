import { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatRelativeTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import AlertChannelModal from '../components/AlertChannelModal';
import { CamerasCell } from '../components/AlertChoices';
import useCameras from '../hooks/useCameras';
import useAlertTest from '../hooks/useAlertTest';
import { CHANNEL_TYPES, channelStatus, lastFailureReason } from '../utils/alerts';

/** Whether a channel works: off, failing with the reason, or working. */
export function ChannelStatus({ channel }) {
  const { t, locale } = useLocale();
  const { state, tone } = channelStatus(channel);
  const reason = state === 'failing' ? lastFailureReason(t, locale, channel) : '';
  return (
    <span className="alert-status">
      <StatusBadge tone={tone} label={t('alerts.status.' + state)} />
      {reason ? (
        <span className="alert-reason" title={channel.LastFailure && channel.LastFailure !== reason ? channel.LastFailure : reason}>
          {reason}
        </span>
      ) : null}
    </span>
  );
}

/** Where a channel sends: the ntfy server and topic, or the webhook address. */
function destination(c) {
  if (c.Type !== 'Ntfy') return c.Url;
  return String(c.Url || '').replace(/\/+$/, '') + '/' + (c.Topic || '');
}

/** ntfy topics and webhooks: ways to get alerts that never go through the Wink relay. */
function AlertChannelsView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { cameras } = useCameras();
  const [version, setVersion] = useState(0);
  const [form, setForm] = useState(null);
  const reload = () => setVersion((v) => v + 1);
  const test = useAlertTest((channel) => apiClient.testNotificationChannel(channel.Id), reload);

  return (
    <ResourceView
      collection="notifications/channels"
      title={t('alerts.channels.title')}
      summary={t('alerts.channels.summary')}
      operations={{ create: true, remove: true }}
      refresh={0}
      version={version}
      onCreate={() => setForm({ channel: null })}
      onOpen={(c) => setForm({ channel: c })}
      deleteMessage={t('alerts.channels.deleteHelp')}
      emptyTitle={t('alerts.channels.emptyTitle')}
      emptyMessage={
        <>
          {t('alerts.channels.emptyMessage')}{' '}
          <a href="https://ntfy.sh" target="_blank" rel="noreferrer">
            {t('alerts.channels.ntfyLink')}
          </a>
        </>
      }
      filters={[{ name: 'type', label: t('alerts.channels.type'), options: CHANNEL_TYPES.map((x) => ({ value: x, label: t('alerts.channels.types.' + x) })) }]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (c) => <strong>{c.Name}</strong> },
        { key: 'Type', label: t('alerts.channels.type'), nowrap: true, render: (c) => t('alerts.channels.types.' + c.Type) },
        { key: 'Url', label: t('alerts.channels.destination'), render: (c) => <span className="mono break-all" dir="ltr">{destination(c)}</span> },
        { key: 'cameras', label: t('alerts.cameras'), nowrap: true, render: (c) => <CamerasCell target={c} kind="channel" /> },
        {
          key: 'LastDeliveredUtc',
          label: t('alerts.lastAlert'),
          nowrap: true,
          render: (c) => (c.LastDeliveredUtc ? <span title={formatDateTime(c.LastDeliveredUtc, locale)}>{formatRelativeTime(c.LastDeliveredUtc, locale)}</span> : t('common.never'))
        },
        { key: 'status', label: t('alerts.status.title'), render: (c) => <ChannelStatus channel={c} /> }
      ]}
      extraActions={(c) => [
        { id: 'open', label: t('form.edit'), icon: 'edit', onClick: () => setForm({ channel: c }) },
        { id: 'test', label: t('alerts.test'), icon: 'zap', disabled: !c.Active, onClick: () => test(c) }
      ]}
    >
      <AlertChannelModal
        open={!!form}
        channel={form && form.channel}
        cameras={cameras}
        onClose={() => setForm(null)}
        onSaved={() => {
          setForm(null);
          reload();
        }}
      />
    </ResourceView>
  );
}

export default AlertChannelsView;
