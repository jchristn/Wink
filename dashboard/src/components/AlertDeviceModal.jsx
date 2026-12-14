import { useEffect, useId, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import Modal from './Modal';
import Icon from './Icon';
import CopyableId from './CopyableId';
import { ErrorBanner, Notice } from './States';
import { AlertChoices, choicesError } from './AlertChoices';
import { inputToMinutes, isPaused, minutesToInput, nextMorning, pauseUntil, quietHoursError } from '../utils/alerts';

function start(device) {
  return {
    name: device.Name || '',
    allCameras: device.AllCameras,
    chosen: [],
    motion: device.MotionAlerts,
    offline: device.OfflineAlerts,
    quietStart: minutesToInput(device.QuietStartMinute),
    quietEnd: minutesToInput(device.QuietEndMinute),
    pause: isPaused(device.PausedUntilUtc) ? 'keep' : 'none'
  };
}

/**
 * Change what one phone gets alerts about: its name, cameras, motion and offline, quiet hours, and a pause. Also sends a
 * test alert, and hands Remove and View JSON back to the page.
 */
function AlertDeviceModal({ device, cameras, onClose, onSaved, onTest, onRemove, onJson }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [testing, setTesting] = useState(false);
  const [camerasLoading, setCamerasLoading] = useState(false);

  useEffect(() => {
    setErrors({});
    setError(null);
    setBusy(false);
    setForm(device ? start(device) : null);
    if (!device || device.AllCameras) return undefined;
    // The chosen cameras are a separate list, so a phone record never carries an unbounded one.
    let current = true;
    setCamerasLoading(true);
    apiClient
      .listNotificationDeviceCameras(device.Id)
      .then((page) => current && setForm((f) => (f ? { ...f, chosen: page.items.map((c) => c.CameraId) } : f)))
      .catch((err) => current && setError(err))
      .finally(() => current && setCamerasLoading(false));
    return () => {
      current = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [device]);

  if (!device || !form) return null;
  const set = (patch) => {
    setForm((f) => ({ ...f, ...patch }));
    setErrors({});
  };

  const submit = async (e) => {
    e.preventDefault();
    const found = {};
    if (!form.name.trim()) found.name = 'form.required';
    const quiet = quietHoursError(form.quietStart, form.quietEnd);
    if (quiet) found.quiet = quiet;
    const cameraProblem = choicesError(form);
    if (cameraProblem) found.cameras = cameraProblem;
    setErrors(found);
    if (Object.keys(found).length) return;
    setBusy(true);
    setError(null);
    try {
      const saved = await apiClient.updateNotificationDevice(device.Id, {
        Name: form.name.trim(),
        AllCameras: form.allCameras,
        CameraIds: form.allCameras ? null : form.chosen,
        MotionAlerts: form.motion,
        OfflineAlerts: form.offline,
        QuietStartMinute: inputToMinutes(form.quietStart),
        QuietEndMinute: inputToMinutes(form.quietEnd),
        PausedUntilUtc: pauseUntil(form.pause, device.PausedUntilUtc)
      });
      notify('success', 'form.saved');
      onSaved(saved);
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  };

  const test = async () => {
    setTesting(true);
    await onTest(device);
    setTesting(false);
  };

  const fieldError = (key) =>
    errors[key] ? (
      <div className="field-error" role="alert">
        {t(errors[key])}
      </div>
    ) : null;
  const morning = formatDateTime(nextMorning(), locale, { weekday: 'short', hour: 'numeric', minute: '2-digit' });

  return (
    <Modal
      open
      onClose={busy ? undefined : onClose}
      size="lg"
      title={t('form.editTitle', { name: device.Name })}
      headerExtra={<CopyableId value={device.Id} />}
      footer={
        <div className="alert-modal-footer">
          <div className="button-row">
            <button type="button" className="button button-secondary" onClick={test} disabled={busy || testing || !device.Active}>
              <Icon name="zap" />
              {testing ? t('alerts.testing') : t('alerts.test')}
            </button>
            <button type="button" className="button button-link" onClick={() => onJson(device)} disabled={busy}>
              <Icon name="code" />
              {t('common.viewJson')}
            </button>
            <button type="button" className="button button-link danger" onClick={() => onRemove(device)} disabled={busy}>
              <Icon name="trash" />
              {t('alerts.phones.remove')}
            </button>
          </div>
          <div className="button-row">
            <button type="button" className="button button-secondary" onClick={onClose} disabled={busy}>
              {t('common.cancel')}
            </button>
            <button type="submit" form={ids + 'form'} className="button button-primary" disabled={busy || camerasLoading}>
              {busy ? t('common.saving') : t('common.save')}
            </button>
          </div>
        </div>
      }
    >
      <form id={ids + 'form'} className="stack" onSubmit={submit} noValidate>
        {!device.Active ? (
          <Notice tone="warning" icon="alert">
            {t(device.InactiveReason === 'TokenExpired' ? 'alerts.phones.expiredHelp' : 'alerts.phones.inactiveHelp')}
          </Notice>
        ) : null}
        <div className="form-field">
          <label htmlFor={ids + 'name'} className="field-label">
            {t('form.name')}
            <span className="required-mark" aria-hidden="true">
              *
            </span>
          </label>
          <input id={ids + 'name'} value={form.name} onChange={(e) => set({ name: e.target.value })} disabled={busy} maxLength={128} autoComplete="off" aria-invalid={!!errors.name || undefined} data-autofocus />
          {fieldError('name')}
          <p className="help-text">{t('alerts.phones.nameHelp', { person: device.UserName || t('common.unknown') })}</p>
        </div>
        <div className="alert-columns">
          <AlertChoices cameras={cameras} value={form} onChange={set} disabled={busy} loading={camerasLoading} error={errors.cameras} />
        </div>
        <fieldset className="alert-fieldset">
          <legend className="field-label">{t('alerts.phones.quietHours')}</legend>
          <p className="help-text">{t('alerts.phones.quietHelp')}</p>
          <div className="alert-quiet">
            <div className="form-field">
              <label htmlFor={ids + 'quietStart'} className="field-label">
                {t('alerts.phones.quietStart')}
              </label>
              <input id={ids + 'quietStart'} type="time" value={form.quietStart} onChange={(e) => set({ quietStart: e.target.value })} disabled={busy} aria-invalid={!!errors.quiet || undefined} />
            </div>
            <div className="form-field">
              <label htmlFor={ids + 'quietEnd'} className="field-label">
                {t('alerts.phones.quietEnd')}
              </label>
              <input id={ids + 'quietEnd'} type="time" value={form.quietEnd} onChange={(e) => set({ quietEnd: e.target.value })} disabled={busy} aria-invalid={!!errors.quiet || undefined} />
            </div>
            {form.quietStart || form.quietEnd ? (
              <button type="button" className="button button-link button-sm" onClick={() => set({ quietStart: '', quietEnd: '' })} disabled={busy}>
                {t('alerts.phones.noQuiet')}
              </button>
            ) : null}
          </div>
          {fieldError('quiet')}
        </fieldset>
        <div className="form-field">
          <label htmlFor={ids + 'pause'} className="field-label">
            {t('alerts.phones.pause')}
          </label>
          <select id={ids + 'pause'} value={form.pause} onChange={(e) => set({ pause: e.target.value })} disabled={busy}>
            {isPaused(device.PausedUntilUtc) ? <option value="keep">{t('alerts.phones.pausedUntil', { time: formatDateTime(device.PausedUntilUtc, locale, { dateStyle: 'medium', timeStyle: 'short' }) })}</option> : null}
            <option value="none">{t('alerts.phones.pauseNone')}</option>
            <option value="1h">{t('alerts.phones.pauseHour')}</option>
            <option value="8h">{t('alerts.phones.pauseEight')}</option>
            <option value="morning">{t('alerts.phones.pauseMorning', { time: morning })}</option>
          </select>
        </div>
        {error ? <ErrorBanner error={error} dismissible={false} /> : null}
      </form>
    </Modal>
  );
}

export default AlertDeviceModal;
