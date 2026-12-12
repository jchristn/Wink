import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import LanguageSelector from '../components/LanguageSelector';
import Icon from '../components/Icon';
import { DEFAULT_SERVER_URL, isInsecureUrl, isServerUrl } from '../shared/client';
import { REPOSITORY_URL } from '../routes';

function loginErrorKey(err) {
  if (err.network) return 'login.errors.unreachable';
  if (err.status === 401) return 'login.errors.rejected';
  if (err.status === 429) return 'login.errors.rateLimited';
  if (err.status === 404) return 'login.errors.notWink';
  return 'login.errors.unexpected';
}

/** Sign in to a Wink server. */
function LoginView() {
  const { t } = useTranslation();
  const { login, serverUrl: savedUrl, restoreError, hasSavedSession, restore } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const ids = useId();
  const [form, setForm] = useState({ url: savedUrl || DEFAULT_SERVER_URL, email: '', password: '', tenantId: '', remember: false });
  const [advanced, setAdvanced] = useState(false);
  const [show, setShow] = useState(false);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));

  useEffect(() => {
    document.title = t('app.documentTitle', { page: t('login.title') });
  }, [t]);

  const submit = async (e) => {
    e.preventDefault();
    if (!isServerUrl(form.url)) return setError({ key: 'login.errors.badUrl' });
    if (!form.email.trim() || !form.password) return setError({ key: 'login.errors.required' });
    setBusy(true);
    setError(null);
    try {
      await login(form);
    } catch (err) {
      setError({ key: loginErrorKey(err) });
      setBusy(false);
    }
    return undefined;
  };

  const themeLabel = theme === 'dark' ? t('topbar.lightMode') : t('topbar.darkMode');
  return (
    <div className="login-page">
      <div className="login-utilities">
        <LanguageSelector compact />
        <button type="button" className="icon-button" onClick={toggleTheme} aria-label={themeLabel} title={themeLabel}>
          <Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} />
        </button>
        <a className="icon-button" href={REPOSITORY_URL} target="_blank" rel="noreferrer" aria-label={t('topbar.repository')} title={t('topbar.repository')}>
          <Icon name="github" size={18} />
        </a>
      </div>
      <main className="login-card">
        <div className="login-brand">
          <img className="login-logo logo-for-light" src="/logo-dark.png" alt={t('app.name')} />
          <img className="login-logo logo-for-dark" src="/logo-light.png" alt={t('app.name')} />
          <p className="login-tagline">{t('login.tagline')}</p>
        </div>
        <h1 className="login-title">{t('login.title')}</h1>
        {restoreError ? (
          <div className="banner banner-warning" role="alert">
            <Icon name="alert" />
            <div className="banner-body">{t(restoreError, { url: savedUrl })}</div>
            {hasSavedSession ? (
              <div className="banner-actions">
                <button type="button" className="button button-secondary button-sm" onClick={restore}>
                  {t('common.retry')}
                </button>
              </div>
            ) : null}
          </div>
        ) : null}
        <form className="login-form" onSubmit={submit} noValidate>
          <div className="form-field">
            <label htmlFor={ids + 'url'} className="field-label">
              {t('login.serverUrl')}
            </label>
            <input id={ids + 'url'} type="url" className="mono" value={form.url} onChange={(e) => set({ url: e.target.value })} placeholder={DEFAULT_SERVER_URL} disabled={busy} autoComplete="url" />
            {isInsecureUrl(form.url) ? <p className="help-text text-warning">{t('login.insecure')}</p> : null}
          </div>
          <div className="form-field">
            <label htmlFor={ids + 'email'} className="field-label">
              {t('login.email')}
            </label>
            <input id={ids + 'email'} type="email" value={form.email} onChange={(e) => set({ email: e.target.value })} disabled={busy} autoComplete="username" autoFocus />
          </div>
          <div className="form-field">
            <label htmlFor={ids + 'password'} className="field-label">
              {t('login.password')}
            </label>
            <div className="input-with-button">
              <input id={ids + 'password'} type={show ? 'text' : 'password'} value={form.password} onChange={(e) => set({ password: e.target.value })} disabled={busy} autoComplete="current-password" spellCheck={false} />
              <button type="button" className="icon-button" onClick={() => setShow((s) => !s)} aria-label={show ? t('login.hide') : t('login.show')} title={show ? t('login.hide') : t('login.show')}>
                <Icon name={show ? 'lock' : 'eye'} />
              </button>
            </div>
          </div>
          {advanced ? (
            <div className="form-field">
              <label htmlFor={ids + 'tenant'} className="field-label">
                {t('login.tenant')}
              </label>
              <input id={ids + 'tenant'} className="mono" value={form.tenantId} onChange={(e) => set({ tenantId: e.target.value })} disabled={busy} autoComplete="off" />
            </div>
          ) : (
            <button type="button" className="button button-link button-sm login-advanced" onClick={() => setAdvanced(true)}>
              {t('login.otherTenant')}
            </button>
          )}
          <label className="checkbox-row">
            <input type="checkbox" checked={form.remember} onChange={(e) => set({ remember: e.target.checked })} disabled={busy} />
            <span>{t('login.remember')}</span>
          </label>
          {error ? (
            <div className="inline-error" role="alert">
              {t(error.key, { url: form.url })}
            </div>
          ) : null}
          <button type="submit" className="button button-primary button-block" disabled={busy}>
            {busy ? t('login.connecting') : t('login.connect')}
          </button>
        </form>
        <p className="login-defaults">{t('login.firstRun')}</p>
      </main>
    </div>
  );
}

export default LoginView;
