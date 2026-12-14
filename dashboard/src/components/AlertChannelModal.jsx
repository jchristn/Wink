import { useEffect, useId, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import Modal from './Modal';
import Icon from './Icon';
import CopyButton from './CopyButton';
import CopyableId from './CopyableId';
import { ErrorBanner } from './States';
import { AlertChoices, choicesError } from './AlertChoices';
import { CHANNEL_TYPES, NTFY_SERVER, SIGNATURE_SAMPLE, isHttpUrl, isTopic, randomSecret, randomTopic, sampleWebhookBody } from '../utils/alerts';

function start(channel, type) {
  if (!channel) {
    return { type, name: '', url: type === 'Ntfy' ? NTFY_SERVER : '', topic: type === 'Ntfy' ? randomTopic() : '', secret: '', made: false, removeSecret: false, allCameras: true, chosen: [], motion: true, offline: true, attach: true, active: true };
  }
  return {
    type: channel.Type,
    name: channel.Name || '',
    url: channel.Url || '',
    topic: channel.Topic || '',
    secret: '',
    made: false,
    removeSecret: false,
    allCameras: channel.AllCameras,
    chosen: [],
    motion: channel.MotionAlerts,
    offline: channel.OfflineAlerts,
    attach: channel.AttachSnapshot,
    active: channel.Active
  };
}

/** The checks a channel form makes before it is sent. Returns { field: i18n key }. */
export function checkChannel(form, stored) {
  const found = {};
  if (!form.name.trim()) found.name = 'form.required';
  if (!isHttpUrl(form.url)) found.url = 'alerts.channels.badUrl';
  if (form.type === 'Ntfy' && !isTopic(form.topic.trim())) found.topic = 'alerts.channels.badTopic';
  if (form.type === 'Webhook' && !form.secret && (!stored || form.removeSecret)) found.secret = 'alerts.channels.needSecret';
  const cameras = choicesError(form);
  if (cameras) found.cameras = cameras;
  return found;
}

/** The request body for a channel form. The secret is left out unless it was typed, made, or removed. */
export function buildChannel(form) {
  const body = {
    Name: form.name.trim(),
    Type: form.type,
    Url: form.url.trim(),
    Topic: form.type === 'Ntfy' ? form.topic.trim() : null,
    AllCameras: form.allCameras,
    CameraIds: form.allCameras ? null : form.chosen,
    MotionAlerts: form.motion,
    OfflineAlerts: form.offline,
    AttachSnapshot: form.type === 'Ntfy' ? form.attach : false,
    Active: form.active
  };
  if (form.secret) body.Secret = form.secret;
  else if (form.removeSecret) body.Secret = null;
  return body;
}

/** A block of code with a copy button. */
function Sample({ title, value, copyLabel }) {
  return (
    <div className="alert-sample">
      <div className="alert-sample-head">
        <span className="section-label">{title}</span>
        <CopyButton value={value} label={copyLabel} />
      </div>
      <pre className="mono alert-sample-code" dir="ltr">
        {value}
      </pre>
    </div>
  );
}

/** Add or change an ntfy topic or a webhook that gets alerts without the relay. */
function AlertChannelModal({ open, channel, cameras, onClose, onSaved }) {
  const { t } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [camerasLoading, setCamerasLoading] = useState(false);

  useEffect(() => {
    setErrors({});
    setError(null);
    setBusy(false);
    setForm(open ? start(channel, 'Ntfy') : null);
    if (!open || !channel || channel.AllCameras) return undefined;
    let current = true;
    setCamerasLoading(true);
    apiClient
      .listNotificationChannelCameras(channel.Id)
      .then((page) => current && setForm((f) => (f ? { ...f, chosen: page.items.map((c) => c.CameraId) } : f)))
      .catch((err) => current && setError(err))
      .finally(() => current && setCamerasLoading(false));
    return () => {
      current = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, channel]);

  if (!open || !form) return null;
  const stored = !!(channel && channel.SecretSet);
  const ntfy = form.type === 'Ntfy';
  const set = (patch) => {
    setForm((f) => ({ ...f, ...patch }));
    setErrors({});
  };

  const submit = async (e) => {
    e.preventDefault();
    const found = checkChannel(form, stored);
    setErrors(found);
    if (Object.keys(found).length) return;
    setBusy(true);
    setError(null);
    try {
      const body = buildChannel(form);
      const saved = channel ? await apiClient.updateNotificationChannel(channel.Id, body) : await apiClient.createNotificationChannel(body);
      notify('success', channel ? 'form.saved' : 'form.created');
      onSaved(saved);
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  };

  const label = (id, text, required) => (
    <label htmlFor={id} className="field-label">
      {text}
      {required ? (
        <span className="required-mark" aria-hidden="true">
          *
        </span>
      ) : null}
    </label>
  );
  const fieldError = (key) =>
    errors[key] ? (
      <div className="field-error" role="alert">
        {t(errors[key])}
      </div>
    ) : null;

  const secretLabel = ntfy ? t('alerts.channels.accessToken') : t('alerts.channels.secret');
  const secretControl = (
    <div className="secret-field">
      <input
        id={ids + 'secret'}
        type={form.made ? 'text' : 'password'}
        className="mono"
        value={form.secret}
        onChange={(e) => set({ secret: e.target.value, made: false })}
        placeholder={stored ? (form.removeSecret ? t('ai.willRemove') : t('alerts.channels.storedKeep', { last4: channel.SecretLastFour || '' })) : undefined}
        disabled={busy || form.removeSecret}
        autoComplete="new-password"
        spellCheck={false}
        aria-invalid={!!errors.secret || undefined}
        aria-describedby={ids + 'secrethelp'}
      />
      {!ntfy ? (
        <button type="button" className="button button-secondary button-sm" onClick={() => set({ secret: randomSecret(), made: true, removeSecret: false })} disabled={busy}>
          <Icon name="key" />
          {t('alerts.channels.makeSecret')}
        </button>
      ) : null}
      {form.made && form.secret ? <CopyButton value={form.secret} label={t('alerts.channels.copySecret')} /> : null}
      {stored ? (
        <button type="button" className={'button button-link button-sm' + (form.removeSecret ? '' : ' danger')} onClick={() => set({ removeSecret: !form.removeSecret, secret: '', made: false })} disabled={busy}>
          {form.removeSecret ? t('ai.undoRemove') : t('ai.remove')}
        </button>
      ) : null}
    </div>
  );

  return (
    <Modal
      open
      onClose={busy ? undefined : onClose}
      size="lg"
      title={channel ? t('form.editTitle', { name: channel.Name }) : t('alerts.channels.add')}
      headerExtra={channel ? <CopyableId value={channel.Id} /> : null}
      footer={
        <>
          <button type="button" className="button button-secondary" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          <button type="submit" form={ids + 'form'} className="button button-primary" disabled={busy || camerasLoading}>
            {busy ? t('common.saving') : t('common.save')}
          </button>
        </>
      }
    >
      <form id={ids + 'form'} className="stack" onSubmit={submit} noValidate>
        <div className="form-field">
          <span className="field-label" id={ids + 'typelabel'}>
            {t('alerts.channels.type')}
          </span>
          <div className="segmented" role="group" aria-labelledby={ids + 'typelabel'}>
            {CHANNEL_TYPES.map((type) => (
              <button
                key={type}
                type="button"
                className={'segment' + (form.type === type ? ' active' : '')}
                aria-pressed={form.type === type}
                disabled={busy || (!!channel && channel.Type !== type)}
                onClick={() => setForm({ ...start(null, type), name: form.name, allCameras: form.allCameras, chosen: form.chosen, motion: form.motion, offline: form.offline, active: form.active })}
              >
                {t('alerts.channels.types.' + type)}
              </button>
            ))}
          </div>
          <p className="help-text">
            {ntfy ? (
              <>
                {t('alerts.channels.ntfyHelp')}{' '}
                <a href="https://ntfy.sh" target="_blank" rel="noreferrer">
                  {t('alerts.channels.ntfyLink')}
                </a>
              </>
            ) : (
              t('alerts.channels.webhookHelp')
            )}
          </p>
        </div>
        <div className="form-field">
          {label(ids + 'name', t('form.name'), true)}
          <input id={ids + 'name'} value={form.name} placeholder={ntfy ? t('alerts.channels.ntfyNamePlaceholder') : t('alerts.channels.webhookNamePlaceholder')} onChange={(e) => set({ name: e.target.value })} disabled={busy} maxLength={128} autoComplete="off" aria-invalid={!!errors.name || undefined} data-autofocus />
          {fieldError('name')}
        </div>
        {ntfy ? (
          <div className="form-pair">
            <div className="form-field">
              {label(ids + 'url', t('alerts.channels.server'), true)}
              <input id={ids + 'url'} type="url" className="mono" value={form.url} onChange={(e) => set({ url: e.target.value })} disabled={busy} autoComplete="off" spellCheck={false} aria-invalid={!!errors.url || undefined} />
              {fieldError('url')}
            </div>
            <div className="form-field">
              {label(ids + 'topic', t('alerts.channels.topic'), true)}
              <div className="input-with-button">
                <input id={ids + 'topic'} className="mono" value={form.topic} onChange={(e) => set({ topic: e.target.value })} disabled={busy} autoComplete="off" spellCheck={false} maxLength={64} aria-invalid={!!errors.topic || undefined} aria-describedby={ids + 'topichelp'} />
                <button type="button" className="button button-secondary button-sm" onClick={() => set({ topic: randomTopic() })} disabled={busy}>
                  {t('alerts.channels.randomTopic')}
                </button>
              </div>
              {fieldError('topic')}
              <p id={ids + 'topichelp'} className="help-text">
                {t('alerts.channels.topicHelp')}
              </p>
            </div>
          </div>
        ) : (
          <div className="form-field">
            {label(ids + 'url', t('alerts.channels.webhookUrl'), true)}
            <input id={ids + 'url'} type="url" className="mono" value={form.url} placeholder="https://" onChange={(e) => set({ url: e.target.value })} disabled={busy} autoComplete="off" spellCheck={false} aria-invalid={!!errors.url || undefined} />
            {fieldError('url')}
          </div>
        )}
        <div className="form-field">
          {label(ids + 'secret', secretLabel, !ntfy)}
          {secretControl}
          {fieldError('secret')}
          <p id={ids + 'secrethelp'} className="help-text">
            {ntfy ? t('alerts.channels.accessTokenHelp') : form.made ? t('alerts.channels.secretMadeHelp') : t('alerts.channels.secretHelp')}
          </p>
        </div>
        {ntfy ? (
          <label className="checkbox-row">
            <input type="checkbox" role="switch" checked={form.attach} onChange={(e) => set({ attach: e.target.checked })} disabled={busy} />
            <span>{t('alerts.channels.attach')}</span>
          </label>
        ) : null}
        <div className="alert-columns">
          <AlertChoices cameras={cameras} value={form} onChange={set} disabled={busy} loading={camerasLoading} error={errors.cameras} />
        </div>
        <label className="checkbox-row">
          <input type="checkbox" role="switch" checked={form.active} onChange={(e) => set({ active: e.target.checked })} disabled={busy} />
          <span>{t('alerts.channels.active')}</span>
        </label>
        {!ntfy ? (
          <details className="alert-details">
            <summary>{t('alerts.channels.samples')}</summary>
            <p className="help-text">{t('alerts.channels.samplesHelp')}</p>
            <Sample title={t('alerts.channels.sampleBody')} value={sampleWebhookBody(t('alerts.channels.sampleCamera'))} copyLabel={t('alerts.channels.copyBody')} />
            <Sample title={t('alerts.channels.sampleCheck')} value={SIGNATURE_SAMPLE} copyLabel={t('alerts.channels.copyCheck')} />
          </details>
        ) : null}
        {error ? <ErrorBanner error={error} dismissible={false} /> : null}
      </form>
    </Modal>
  );
}

export default AlertChannelModal;
