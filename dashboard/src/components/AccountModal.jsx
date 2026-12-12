import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import Modal from './Modal';
import { describeError } from '../utils/errors';

/** The signed-in person: change the password. Changing it ends every session, so it leads back to sign-in. */
function AccountModal({ open, onClose }) {
  const { t } = useTranslation();
  const { apiClient, principal, forget } = useAuth();
  const ids = useId();
  const [form, setForm] = useState({ current: '', next: '', repeat: '' });
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);

  const close = () => {
    setForm({ current: '', next: '', repeat: '' });
    setError(null);
    onClose();
  };

  const submit = async (e) => {
    e.preventDefault();
    if (form.next.length < 8) return setError(t('account.tooShort'));
    if (form.next !== form.repeat) return setError(t('account.mismatch'));
    setBusy(true);
    setError(null);
    try {
      await apiClient.changePassword(form.current, form.next);
      forget('account.changed');
    } catch (err) {
      setError(describeError(t, err));
      setBusy(false);
    }
    return undefined;
  };

  const field = (key, label, autoComplete) => (
    <div className="form-field">
      <label htmlFor={ids + key} className="field-label">
        {label}
      </label>
      <input id={ids + key} type="password" value={form[key]} onChange={(e) => setForm({ ...form, [key]: e.target.value })} autoComplete={autoComplete} required />
    </div>
  );

  return (
    <Modal
      open={open}
      onClose={close}
      title={t('account.title')}
      subtitle={principal && principal.PrincipalName}
      size="sm"
      footer={
        <button type="submit" form={ids + 'form'} className="button button-primary" disabled={busy}>
          {busy ? t('common.saving') : t('account.change')}
        </button>
      }
    >
      <form id={ids + 'form'} onSubmit={submit} className="stack">
        {field('current', t('account.current'), 'current-password')}
        {field('next', t('account.next'), 'new-password')}
        {field('repeat', t('account.repeat'), 'new-password')}
        <p className="help-text">{t('account.help')}</p>
        {error ? (
          <div className="inline-error" role="alert">
            {error}
          </div>
        ) : null}
      </form>
    </Modal>
  );
}

export default AccountModal;
