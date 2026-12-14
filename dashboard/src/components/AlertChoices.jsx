import { useId } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatList, formatNumber } from '../i18n/formatters';
import useRemote from '../hooks/useRemote';

/**
 * What a phone or a channel gets alerts about: every camera or chosen ones, and motion or a camera going offline.
 * `value` is { allCameras, chosen, motion, offline }; `onChange` receives the parts that changed.
 */
export function AlertChoices({ cameras, value, onChange, disabled = false, loading = false, error = null }) {
  const { t } = useLocale();
  const ids = useId();
  const toggle = (id, on) => onChange({ chosen: on ? [...value.chosen, id] : value.chosen.filter((x) => x !== id) });
  return (
    <>
      <fieldset className="alert-fieldset">
        <legend className="field-label">{t('alerts.cameras')}</legend>
        <label className="checkbox-row">
          <input type="radio" name={ids + 'scope'} checked={value.allCameras} onChange={() => onChange({ allCameras: true })} disabled={disabled} />
          <span>{t('alerts.allCamerasLong')}</span>
        </label>
        <label className="checkbox-row">
          <input type="radio" name={ids + 'scope'} checked={!value.allCameras} onChange={() => onChange({ allCameras: false })} disabled={disabled} />
          <span>{t('alerts.chosenCameras')}</span>
        </label>
        {!value.allCameras ? (
          loading ? (
            <p className="help-text">{t('common.loading')}</p>
          ) : cameras.length ? (
            <ul className="alert-camera-list" aria-label={t('alerts.cameras')}>
              {cameras.map((c) => (
                <li key={c.Id}>
                  <label className="checkbox-row">
                    <input type="checkbox" checked={value.chosen.includes(c.Id)} onChange={(e) => toggle(c.Id, e.target.checked)} disabled={disabled} aria-invalid={!!error || undefined} />
                    <span>{c.Name}</span>
                  </label>
                </li>
              ))}
            </ul>
          ) : (
            <p className="help-text">{t('alerts.noCameras')}</p>
          )
        ) : null}
        {error ? (
          <div className="field-error" role="alert">
            {t(error)}
          </div>
        ) : null}
      </fieldset>
      <fieldset className="alert-fieldset">
        <legend className="field-label">{t('alerts.when')}</legend>
        <label className="checkbox-row">
          <input type="checkbox" role="switch" checked={value.motion} onChange={(e) => onChange({ motion: e.target.checked })} disabled={disabled} />
          <span>{t('alerts.motion')}</span>
        </label>
        <label className="checkbox-row">
          <input type="checkbox" role="switch" checked={value.offline} onChange={(e) => onChange({ offline: e.target.checked })} disabled={disabled} />
          <span>{t('alerts.offline')}</span>
        </label>
      </fieldset>
    </>
  );
}

/** The problem with a camera choice, as an i18n key, or null. */
export function choicesError(value) {
  return !value.allCameras && !value.chosen.length ? 'alerts.chooseCamera' : null;
}

/** "All" or the number of chosen cameras, with their names as a tooltip. `kind` is device or channel. */
export function CamerasCell({ target, kind }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const wanted = !target.AllCameras && target.CameraCount > 0;
  const names = useRemote(
    () => (kind === 'device' ? apiClient.listNotificationDeviceCameras(target.Id) : apiClient.listNotificationChannelCameras(target.Id)),
    [apiClient, kind, target.Id, target.LastUpdateUtc],
    { enabled: wanted }
  );
  if (target.AllCameras) return t('alerts.all');
  const text = t('alerts.cameraCount', { count: target.CameraCount, value: formatNumber(target.CameraCount, locale) });
  const list = names.data ? formatList(names.data.items.map((c) => c.CameraName), locale) : null;
  return list ? (
    <span title={list}>
      {text}
      <span className="sr-only">{' ' + t('alerts.cameraNames', { names: list })}</span>
    </span>
  ) : (
    text
  );
}

export default AlertChoices;
