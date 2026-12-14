import { useId, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import CopyableId from './CopyableId';
import Icon from './Icon';
import StatusBadge from './StatusBadge';
import { ErrorBanner, LoadingState, Notice } from './States';
import useRemote from '../hooks/useRemote';
import { describeError } from '../utils/errors';

/** The time zone of this browser, offered when the household has none yet. */
function browserZone() {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
  } catch {
    return 'UTC';
  }
}

function zones() {
  try {
    return Intl.supportedValuesOf('timeZone');
  } catch {
    return [browserZone()];
  }
}

/** A clock time without a zone, as the camera writes it, shown in the reader's way. */
function clockText(value, locale) {
  if (!value) return null;
  // Read as UTC and shown in UTC, so the time stays as the camera wrote it.
  return formatDateTime(value + 'Z', locale, { dateStyle: 'medium', timeStyle: 'medium', timeZone: 'UTC' });
}

/** How one interface did: works, needs the camera password, or did not answer. */
function interfaceState(face) {
  if (face.NeedsSignIn) return 'signIn';
  if (!face.Answered) return 'none';
  return 'works';
}

/**
 * The camera itself, asked now: what it is, how Wink talks to it, the text it writes on its picture, and its clock.
 * Wink can change the text and the time zone through ONVIF or the manufacturer's interface, when the camera allows.
 */
function CameraDevicePanel({ camera, onSignIn }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const { data: device, error, loading, reload, setData } = useRemote(() => apiClient.getCameraDevice(camera.Id), [apiClient, camera.Id]);
  const [label, setLabel] = useState(null);
  const [chosen, setZone] = useState(null);
  const [busy, setBusy] = useState(null);

  const run = async (what, work) => {
    setBusy(what);
    try {
      await work();
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    } finally {
      setBusy(null);
    }
  };

  const saveLabel = (text) =>
    run('label', async () => {
      setData(await apiClient.changeCameraDevice(camera.Id, { Label: text }));
      setLabel(null);
      notify('success', 'cameras.device.labelSaved');
    });

  const setClock = () =>
    run('clock', async () => {
      setData(await apiClient.changeCameraDevice(camera.Id, { SetClock: true }));
      notify('success', 'cameras.device.clockSet');
    });

  const setAllClocks = () =>
    run('all', async () => {
      const results = await apiClient.setCameraClocks(chosen ?? device?.TimeZone ?? browserZone());
      const failed = results.filter((r) => !r.Success);
      if (failed.length) notify('error', 'cameras.device.someClocks', { count: failed.length, names: failed.map((r) => r.CameraName).join(', ') });
      else notify('success', 'cameras.device.allClocks', { count: results.length });
      reload();
    });

  const unknown = <span className="muted">{t('common.unknown')}</span>;
  const header = (
    <div className="panel-header">
      <h2 id={ids + 'title'} className="panel-title">
        {t('cameras.device.title')}
      </h2>
      <button type="button" className="button button-link button-sm" onClick={reload} disabled={loading}>
        <Icon name="refresh" size={14} />
        {t('cameras.device.askAgain')}
      </button>
    </div>
  );

  if (!device) {
    return (
      <section className="panel device-panel" aria-labelledby={ids + 'title'}>
        {header}
        {error ? <ErrorBanner error={error} onRetry={reload} /> : <LoadingState label={t('cameras.device.asking')} />}
      </section>
    );
  }

  const facts = [
    [t('cameras.device.webPage'), device.WebUrl ? <a href={device.WebUrl} target="_blank" rel="noopener noreferrer" className="mono">{device.WebUrl}</a> : unknown],
    [t('cameras.device.maker'), [device.Manufacturer, device.Model].filter(Boolean).join(' ') || unknown],
    [t('cameras.device.deviceName'), device.DeviceName || unknown],
    [t('cameras.firmware'), device.FirmwareVersion || unknown],
    [t('cameras.serial'), device.SerialNumber ? <CopyableId value={device.SerialNumber} label={t('common.copy')} /> : unknown],
    [t('cameras.device.hardware'), device.HardwareId || unknown],
    [t('cameras.device.mac'), device.MacAddress ? <CopyableId value={device.MacAddress} label={t('common.copy')} /> : unknown],
    [t('cameras.device.services'), device.OnvifServices.length ? device.OnvifServices.join(', ') : unknown]
  ];
  const needsSignIn = device.Interfaces.some((i) => i.NeedsSignIn);
  const editing = label !== null;

  return (
    <section className="panel device-panel" aria-labelledby={ids + 'title'}>
      {header}
      {device.Message ? <Notice tone="warning" icon="alert">{device.Message}</Notice> : null}
      <p className="help-text">{t('cameras.device.readAt', { time: formatDateTime(device.ReadUtc, locale, { timeStyle: 'medium' }) })}</p>

      <div className="device-grid">
        <div>
          <h3 className="device-heading">{t('cameras.device.about')}</h3>
          <dl className="fact-list">
            {facts.map(([name, value]) => (
              <div key={name}>
                <dt>{name}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        </div>

        <div>
          <h3 className="device-heading">{t('cameras.device.interfaces')}</h3>
          <ul className="device-interfaces">
            {device.Interfaces.map((face) => {
              const state = interfaceState(face);
              const can = [face.CanSetLabel ? t('cameras.device.canLabel') : null, face.CanSetClock ? t('cameras.device.canClock') : null].filter(Boolean);
              return (
                <li key={face.Name}>
                  <span className="device-interface-name">{face.Name}</span>
                  <StatusBadge tone={state === 'works' ? 'success' : state === 'signIn' ? 'warning' : 'neutral'} label={t('cameras.device.state.' + state)} />
                  {state === 'works' && can.length ? <span className="muted">{can.join(', ')}</span> : null}
                  {state !== 'works' && face.Message ? <span className="muted">{face.Message}</span> : null}
                </li>
              );
            })}
          </ul>
          {needsSignIn ? (
            <p className="help-text">
              {t('cameras.device.signInHelp')}{' '}
              <button type="button" className="button button-link button-sm" onClick={onSignIn}>
                {t('cameras.signIn')}
              </button>
            </p>
          ) : null}
        </div>

        <div>
          <h3 className="device-heading" id={ids + 'label'}>
            {t('cameras.device.label')}
          </h3>
          <p className="help-text">{t('cameras.device.labelHelp')}</p>
          {editing ? (
            <form
              className="device-form"
              onSubmit={(e) => {
                e.preventDefault();
                saveLabel(label);
              }}
            >
              <input aria-labelledby={ids + 'label'} value={label} onChange={(e) => setLabel(e.target.value)} maxLength={64} disabled={busy === 'label'} data-autofocus />
              <button type="submit" className="button button-primary button-sm" disabled={busy === 'label'}>
                {t('common.save')}
              </button>
              <button type="button" className="button button-secondary button-sm" onClick={() => setLabel(null)} disabled={busy === 'label'}>
                {t('common.cancel')}
              </button>
            </form>
          ) : (
            <div className="device-value">
              <span className={device.Label ? 'device-label' : 'muted'}>{device.Label ?? t('cameras.device.labelUnknown')}</span>
              {device.LabelInterface ? (
                <>
                  <button type="button" className="button button-secondary button-sm" onClick={() => setLabel(device.Label ?? '')}>
                    {t('form.edit')}
                  </button>
                  {device.Label !== camera.Name ? (
                    <button type="button" className="button button-secondary button-sm" onClick={() => saveLabel(camera.Name)} disabled={busy === 'label'}>
                      {t('cameras.device.useName', { name: camera.Name })}
                    </button>
                  ) : null}
                </>
              ) : null}
            </div>
          )}
          {!device.LabelInterface ? <p className="help-text">{t(needsSignIn ? 'cameras.device.labelNeedsSignIn' : 'cameras.device.labelCannot')}</p> : null}
        </div>

        <div>
          <h3 className="device-heading">{t('cameras.device.clock')}</h3>
          <dl className="fact-list">
            <div>
              <dt>{t('cameras.device.cameraTime')}</dt>
              <dd>
                {clockText(device.CameraTime, locale) ?? unknown}
                {device.ClockCorrect === true ? <StatusBadge tone="success" label={t('cameras.device.correct')} /> : null}
                {device.ClockCorrect === false ? <StatusBadge tone="danger" label={t('cameras.device.wrong')} /> : null}
              </dd>
            </div>
            <div>
              <dt>{t('cameras.device.cameraZone')}</dt>
              <dd>
                {device.ClockTimeZone ? <bdi className="mono">{device.ClockTimeZone}</bdi> : unknown}
                {device.ClockMode ? <span className="muted"> ({device.ClockMode === 'NTP' ? t('cameras.device.ntp') : t('cameras.device.manual')})</span> : null}
              </dd>
            </div>
            <div>
              <dt>{t('cameras.device.householdZone')}</dt>
              <dd>{device.TimeZone ? <bdi>{device.TimeZone}</bdi> : <span className="muted">{t('cameras.device.noZone')}</span>}</dd>
            </div>
          </dl>
          {device.TimeZone && device.ClockInterface && device.ClockCorrect !== true ? (
            <button type="button" className="button button-primary button-sm" onClick={setClock} disabled={!!busy}>
              <Icon name="clock" size={14} />
              {busy === 'clock' ? t('cameras.device.setting') : t('cameras.device.setClock', { zone: device.TimeZone })}
            </button>
          ) : null}
          {!device.ClockInterface ? <p className="help-text">{t(needsSignIn ? 'cameras.device.clockNeedsSignIn' : 'cameras.device.clockCannot')}</p> : null}
          <div className="device-form">
            <select aria-label={t('cameras.device.householdZone')} value={chosen ?? device.TimeZone ?? browserZone()} onChange={(e) => setZone(e.target.value)} disabled={!!busy}>
              {zones().map((z) => (
                <option key={z} value={z}>
                  {z}
                </option>
              ))}
            </select>
            <button type="button" className="button button-secondary button-sm" onClick={setAllClocks} disabled={!!busy}>
              {busy === 'all' ? t('cameras.device.setting') : t('cameras.device.setAll')}
            </button>
          </div>
          <p className="help-text">{t('cameras.device.setAllHelp')}</p>
        </div>
      </div>
    </section>
  );
}

export default CameraDevicePanel;
