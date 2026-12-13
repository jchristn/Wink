import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import Modal from './Modal';
import Icon from './Icon';
import { ErrorBanner } from './States';
import { CameraPreview } from './VideoPlayer';
import { atDetectedAddress, makeAndModel } from '../utils/cameras';

/**
 * The short way to set up a camera that Wink found: a name, and the user name and password of the camera. With `moved`, the
 * camera is also pointed at the address where the search saw it last.
 */
function CameraSetupModal({ camera, moved = false, onClose, onSaved, onManual }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [form, setForm] = useState({ name: '', username: '', password: '' });
  const [show, setShow] = useState(false);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [preview, setPreview] = useState({ credentials: {}, attempt: 0 });

  useEffect(() => {
    if (!camera) return;
    setForm({ name: camera.IsNew ? '' : camera.Name, username: camera.Username || '', password: '' });
    setShow(false);
    setError(null);
    setBusy(false);
    setPreview({ credentials: {}, attempt: 0 });
  }, [camera]);

  if (!camera) return null;
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const details = [
    [t('cameras.model'), makeAndModel(camera)],
    [t('cameras.address'), moved ? camera.DetectedHostname : camera.Hostname],
    [t('cameras.firmware'), camera.FirmwareVersion]
  ].filter(([, value]) => value);

  const showVideo = () => setPreview((p) => ({ credentials: { Username: form.username.trim() || undefined, Password: form.password || undefined }, attempt: p.attempt + 1 }));

  const submit = async (e) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      if (moved) await apiClient.update('cameras', camera.Id, { ...atDetectedAddress(camera), Username: form.username.trim() || null, Password: form.password });
      const saved = await apiClient.signInCamera(camera.Id, { Name: form.name.trim() || camera.Name, Username: form.username.trim(), Password: form.password });
      notify('success', 'cameras.ready', { name: saved.Name });
      onSaved(saved);
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  };

  return (
    <Modal
      open
      size="full"
      onClose={busy ? undefined : onClose}
      title={moved ? t('cameras.movedTitle', { name: camera.Name }) : camera.IsNew ? t('cameras.setUpTitle') : t('cameras.needsSignIn', { name: camera.Name })}
      footer={
        <>
          <button type="button" className="button button-secondary" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          <button type="submit" form={ids + 'form'} className="button button-primary" disabled={busy}>
            {busy ? t('cameras.signingIn') : t('cameras.signIn')}
          </button>
        </>
      }
    >
      <div className="setup-layout">
        <div className="setup-video">
          <CameraPreview cameraId={camera.Id} credentials={preview.credentials} attempt={preview.attempt} hint={t('cameras.previewHint')} label={t('live.videoOf', { name: camera.Name })} />
          <p className="help-text">{t('cameras.previewHelp')}</p>
        </div>
        <form id={ids + 'form'} className="stack setup-form" onSubmit={submit} noValidate>
          {details.length ? (
            <dl className="fact-row">
              {details.map(([label, value]) => (
                <div key={label}>
                  <dt>{label}</dt>
                  <dd>{value}</dd>
                </div>
              ))}
            </dl>
          ) : null}
          <div className="form-field">
            <label htmlFor={ids + 'name'} className="field-label">
              {t('cameras.nameIt')}
            </label>
            <input id={ids + 'name'} value={form.name} onChange={(e) => set({ name: e.target.value })} placeholder={camera.IsNew ? t('cameras.nameExample') : camera.Name} disabled={busy} maxLength={128} autoComplete="off" data-autofocus />
          </div>
          <div className="form-pair">
            <div className="form-field">
              <label htmlFor={ids + 'user'} className="field-label">
                {t('cameras.username')}
              </label>
              <input id={ids + 'user'} value={form.username} onChange={(e) => set({ username: e.target.value })} disabled={busy} autoComplete="off" autoCapitalize="none" spellCheck={false} />
            </div>
            <div className="form-field">
              <label htmlFor={ids + 'password'} className="field-label">
                {t('cameras.password')}
              </label>
              <div className="input-reveal">
                <input id={ids + 'password'} type={show ? 'text' : 'password'} value={form.password} onChange={(e) => set({ password: e.target.value })} disabled={busy} autoComplete="new-password" spellCheck={false} />
                <button type="button" className="icon-button input-reveal-button" onClick={() => setShow((s) => !s)} aria-label={show ? t('login.hide') : t('login.show')} title={show ? t('login.hide') : t('login.show')}>
                  <Icon name={show ? 'eyeOff' : 'eye'} />
                </button>
              </div>
            </div>
          </div>
          <div>
            <button type="button" className="button button-secondary" onClick={showVideo} disabled={busy}>
              <Icon name="video" />
              {t('cameras.preview')}
            </button>
          </div>
          <p className="help-text">{t('cameras.signInHelp')}</p>
          {error ? <ErrorBanner error={error} dismissible={false} titleKey={error.network ? null : 'cameras.signInFailed'} /> : null}
          {onManual ? (
            <p className="help-text">
              {t('cameras.noOnvif')}{' '}
              <button type="button" className="button-inline" onClick={() => onManual(camera)} disabled={busy}>
                {t('cameras.enterByHand')}
              </button>
            </p>
          ) : null}
        </form>
      </div>
    </Modal>
  );
}

export default CameraSetupModal;
