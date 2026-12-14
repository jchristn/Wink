import { useId, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatNumber, formatRelativeTime } from '../i18n/formatters';
import ConfirmModal from './ConfirmModal';
import CopyableId from './CopyableId';
import StatusBadge from './StatusBadge';
import { LoadingState } from './States';
import useRemote from '../hooks/useRemote';
import { describeError } from '../utils/errors';

/** On, off, connected, or in trouble. */
function relayState(status) {
  if (!status.Enabled) return { key: 'off', tone: 'neutral' };
  if (status.LastError) return { key: 'trouble', tone: 'danger' };
  if (!status.Registered) return { key: 'notRegistered', tone: 'warning' };
  return { key: 'connected', tone: 'success' };
}

/**
 * The Wink relay inside Settings > Alerts: its status, the switch, and registering or forgetting this server. Turning
 * it on first says in plain words what leaves the house. `onChange` saves settings changes ({ path: value }) and
 * returns once they are saved; `includeNames` is the current camera-names setting.
 */
function RelayPanel({ includeNames, onChange, disabled = false }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const status = useRemote(() => apiClient.getRelayStatus(), [apiClient]);
  const [asking, setAsking] = useState(false);
  const [names, setNames] = useState(true);
  const [confirmError, setConfirmError] = useState(null);
  const [forgetting, setForgetting] = useState(false);
  const [forgetError, setForgetError] = useState(null);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const data = status.data;

  const register = async () => {
    setError(null);
    try {
      const next = await apiClient.registerRelay();
      status.setData(next);
      // A server that is already registered gets its status back, with the relay's error when it cannot be reached.
      if (next && next.LastError) notify('error', 'alerts.relay.registerFailed', {}, next.LastError);
      else notify('success', 'alerts.relay.registered');
    } catch (err) {
      setError(describeError(t, err));
      status.reload();
    }
  };

  const turnOn = async () => {
    setConfirmError(null);
    try {
      await onChange({ 'Notifications.Relay.Enable': true, 'Notifications.IncludeCameraNames': names });
    } catch (err) {
      setConfirmError(describeError(t, err));
      return;
    }
    setAsking(false);
    await register();
  };

  const turnOff = async () => {
    setBusy(true);
    setError(null);
    try {
      await onChange({ 'Notifications.Relay.Enable': false });
      notify('success', 'alerts.relay.turnedOff');
      await status.reload();
    } catch (err) {
      setError(describeError(t, err));
    } finally {
      setBusy(false);
    }
  };

  const forget = async () => {
    setForgetError(null);
    try {
      status.setData(await apiClient.forgetRelay());
      setForgetting(false);
      notify('success', 'alerts.relay.forgotten');
    } catch (err) {
      setForgetError(describeError(t, err));
    }
  };

  const explanation = (
    <>
      <p>{t('alerts.relay.explain')}</p>
      <p>{t('alerts.relay.explainNot')}</p>
    </>
  );
  const state = data ? relayState(data) : null;
  const working = disabled || busy || !data;

  return (
    <div className="relay-panel">
      <div className="relay-head">
        <label className="toggle-row">
          <input
            id={ids + 'switch'}
            type="checkbox"
            role="switch"
            checked={!!(data && data.Enabled)}
            onChange={(e) => {
              if (e.target.checked) {
                setNames(includeNames !== false);
                setConfirmError(null);
                setAsking(true);
              } else turnOff();
            }}
            disabled={working}
          />
          <span>{t('alerts.relay.switch')}</span>
        </label>
        {state ? <StatusBadge tone={state.tone} label={t('alerts.relay.states.' + state.key)} /> : null}
      </div>
      <div className="help-text relay-explain">{explanation}</div>
      {!data && status.loading ? <LoadingState compact /> : null}
      {status.error ? (
        <div className="inline-error" role="alert">
          {t('alerts.relay.statusFailed', { message: describeError(t, status.error) })}
        </div>
      ) : null}
      {data && data.Enabled && data.LastError ? (
        <div className="inline-error" role="alert">
          {t('alerts.relay.lastError', { message: data.LastError })}
        </div>
      ) : null}
      {error ? (
        <div className="inline-error" role="alert">
          {error}
        </div>
      ) : null}
      {data ? (
        <dl className="fact-row">
          <div>
            <dt>{t('alerts.relay.address')}</dt>
            <dd className="mono break-all" dir="ltr">
              {data.Url}
            </dd>
          </div>
          <div>
            <dt>{t('alerts.relay.serverId')}</dt>
            <dd>{data.ServerId ? <CopyableId value={data.ServerId} /> : data.Registered ? t('alerts.relay.registeredNoId') : t('alerts.relay.notRegistered')}</dd>
          </div>
          <div>
            <dt>{t('alerts.relay.phones')}</dt>
            <dd>{formatNumber(data.DeviceCount, locale)}</dd>
          </div>
          <div>
            <dt>{t('alerts.relay.lastContact')}</dt>
            <dd title={data.LastContactUtc ? formatDateTime(data.LastContactUtc, locale) : undefined}>{data.LastContactUtc ? formatRelativeTime(data.LastContactUtc, locale) : t('common.never')}</dd>
          </div>
        </dl>
      ) : null}
      {data && (data.Enabled || data.Registered) ? (
        <div className="button-row">
          {data.Enabled ? (
            <button type="button" className="button button-secondary button-sm" onClick={register} disabled={working}>
              {t('alerts.relay.registerAgain')}
            </button>
          ) : null}
          {data.Registered ? (
            <button
              type="button"
              className="button button-link button-sm danger"
              onClick={() => {
                setForgetError(null);
                setForgetting(true);
              }}
              disabled={working}
            >
              {t('alerts.relay.forget')}
            </button>
          ) : null}
        </div>
      ) : null}
      <ConfirmModal
        open={asking}
        title={t('alerts.relay.confirmTitle')}
        message={t('alerts.relay.confirmMessage')}
        detail={
          <div className="stack relay-confirm">
            {explanation}
            <label className="checkbox-row">
              <input type="checkbox" checked={names} onChange={(e) => setNames(e.target.checked)} />
              <span>{t('alerts.relay.includeNames')}</span>
            </label>
            <p className="help-text">{names ? t('alerts.relay.includeNamesOn') : t('alerts.relay.includeNamesOff')}</p>
          </div>
        }
        confirmLabel={t('alerts.relay.turnOn')}
        error={confirmError}
        onCancel={() => setAsking(false)}
        onConfirm={turnOn}
      />
      <ConfirmModal
        open={forgetting}
        danger
        title={t('alerts.relay.forgetTitle')}
        message={t('alerts.relay.forgetMessage')}
        confirmLabel={t('alerts.relay.forget')}
        error={forgetError}
        onCancel={() => setForgetting(false)}
        onConfirm={forget}
      />
    </div>
  );
}

export default RelayPanel;
