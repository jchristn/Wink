import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import Modal from './Modal';
import Icon from './Icon';
import { ErrorBanner, Notice } from './States';
import { ENV_PREFIX, isFieldShown, isSecretField } from '../shared/ai';
import { buildConnection, checkConnection, startConnection } from '../utils/aiConnection';

function FieldError({ message }) {
  return message ? (
    <div className="field-error" role="alert">
      {message}
    </div>
  ) : null;
}

/** A value that can be written but never read: shows that one is stored, and can replace or remove it. */
function SecretField({ id, type = 'Secret', stored, value, removed, onChange, onRemove, disabled, invalid }) {
  const { t } = useTranslation();
  const common = {
    id,
    className: 'mono',
    value,
    disabled: disabled || removed,
    onChange: (e) => onChange(e.target.value),
    placeholder: stored ? (removed ? t('ai.willRemove') : t('ai.storedKeep')) : undefined,
    autoComplete: 'new-password',
    spellCheck: false,
    'aria-invalid': invalid || undefined
  };
  return (
    <div className="secret-field">
      {type === 'SecretText' ? <textarea {...common} rows={4} /> : <input {...common} type="password" />}
      {stored ? (
        <button type="button" className={'button button-link button-sm' + (removed ? '' : ' danger')} onClick={() => onRemove(!removed)} disabled={disabled}>
          {removed ? t('ai.undoRemove') : t('ai.remove')}
        </button>
      ) : null}
    </div>
  );
}

/** Add or change an AI connection. The server's catalog says which fields each provider has. */
function AiConnectionModal({ kind, connection, providers, onClose, onSaved }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const harness = kind === 'Harness';

  useEffect(() => {
    setErrors({});
    setError(null);
    setBusy(false);
    setForm(kind ? startConnection(connection, providers) : null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [kind, connection]);

  if (!kind || !form) return null;
  const provider = providers.find((p) => p.Provider === form.provider) || null;
  const stored = (connection && connection.SecretNames) || [];
  const set = (patch) => {
    setForm((f) => ({ ...f, ...patch }));
    setErrors({});
  };
  const setValue = (name, value) => set({ values: { ...form.values, [name]: value } });
  const setSecret = (name, value) => set({ secrets: { ...form.secrets, [name]: value } });
  const setRemoved = (name, removed) => set({ removed: removed ? [...form.removed, name] : form.removed.filter((n) => n !== name), secrets: { ...form.secrets, [name]: '' } });

  const submit = async (e) => {
    e.preventDefault();
    const found = checkConnection(form, provider, stored);
    setErrors(Object.fromEntries(Object.entries(found).map(([k, v]) => [k, t(v)])));
    if (Object.keys(found).length) return;
    setBusy(true);
    setError(null);
    try {
      const body = buildConnection(form, provider);
      const saved = connection ? await apiClient.update('ai/connections', connection.Id, body) : await apiClient.create('ai/connections', body);
      notify('success', connection ? 'form.saved' : 'form.created');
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

  const control = (f) => {
    const id = ids + f.Name;
    const invalid = !!errors[f.Name];
    if (isSecretField(f)) {
      return (
        <SecretField
          id={id}
          type={f.Type}
          stored={stored.includes(f.Name)}
          value={form.secrets[f.Name] || ''}
          removed={form.removed.includes(f.Name)}
          onChange={(v) => setSecret(f.Name, v)}
          onRemove={(v) => setRemoved(f.Name, v)}
          disabled={busy}
          invalid={invalid}
        />
      );
    }
    if (f.Type === 'Choice') {
      return (
        <select id={id} value={form.values[f.Name] ?? f.Default ?? ''} onChange={(e) => setValue(f.Name, e.target.value)} disabled={busy}>
          {f.Required || f.Default ? null : <option value="">{t('form.choose')}</option>}
          {f.Options.map((o) => (
            <option key={o} value={o}>
              {t('ai.options.' + o, { defaultValue: o })}
            </option>
          ))}
        </select>
      );
    }
    return (
      <input id={id} type={f.Type === 'Url' ? 'url' : 'text'} className={f.Type === 'Url' ? 'mono' : undefined} value={form.values[f.Name] ?? ''} placeholder={f.Default || undefined} onChange={(e) => setValue(f.Name, e.target.value)} disabled={busy} autoComplete="off" spellCheck={false} aria-invalid={invalid || undefined} />
    );
  };

  const fields = provider ? provider.Fields.filter((f) => isFieldShown(f, form.values, provider.Fields)) : [];
  const plain = fields.filter((f) => !f.Name.startsWith(ENV_PREFIX));
  const suggested = fields.filter((f) => f.Name.startsWith(ENV_PREFIX));

  return (
    <Modal
      open
      onClose={busy ? undefined : onClose}
      size="lg"
      title={connection ? t('form.editTitle', { name: connection.Name }) : harness ? t('ai.addHarness') : t('ai.addEndpoint')}
      footer={
        <>
          <button type="button" className="button button-secondary" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          <button type="submit" form={ids + 'form'} className="button button-primary" disabled={busy || !provider}>
            {busy ? t('common.saving') : t('common.save')}
          </button>
        </>
      }
    >
      <form id={ids + 'form'} className="stack" onSubmit={submit} noValidate>
        <div className="form-pair">
          <div className="form-field">
            {label(ids + 'provider', harness ? t('ai.harness') : t('ai.service'), true)}
            <select id={ids + 'provider'} value={form.provider} onChange={(e) => set({ provider: e.target.value, values: {}, secrets: {}, removed: [] })} disabled={busy || !!connection} data-autofocus>
              {providers.map((p) => (
                <option key={p.Provider} value={p.Provider}>
                  {p.Name}
                </option>
              ))}
            </select>
          </div>
          <div className="form-field">
            {label(ids + 'name', t('form.name'))}
            <input id={ids + 'name'} value={form.name} placeholder={provider ? provider.Name : ''} onChange={(e) => set({ name: e.target.value })} disabled={busy} maxLength={128} autoComplete="off" />
          </div>
        </div>
        {harness ? <Notice icon="info">{t('ai.harnessInstall')}</Notice> : null}
        <div className="form-field">
          {label(ids + 'model', t('ai.model'))}
          <input id={ids + 'model'} className="mono" value={form.model} onChange={(e) => set({ model: e.target.value })} disabled={busy} autoComplete="off" spellCheck={false} aria-describedby={ids + 'modelhelp'} />
          <p id={ids + 'modelhelp'} className="help-text">
            {t('ai.modelHelp')}
          </p>
        </div>
        <div className="field-columns">
          {plain.map((f) => (
            <div key={f.Name} className={'form-field' + (f.Type === 'SecretText' || f.Type === 'Url' ? ' field-grid-wide' : '')}>
              {label(ids + f.Name, t('ai.fields.' + f.Name, { defaultValue: f.Label }), f.Required)}
              {control(f)}
              <FieldError message={errors[f.Name]} />
            </div>
          ))}
        </div>
        {harness ? (
          <fieldset className="env-section">
            <legend className="section-label">{t('ai.environment')}</legend>
            <p className="help-text">{t('ai.environmentHelp')}</p>
            {suggested.map((f) => (
              <div key={f.Name} className="env-row">
                {label(ids + f.Name, f.Label, f.Required)}
                {control(f)}
                <FieldError message={errors[f.Name]} />
              </div>
            ))}
            {form.variables.map((v, i) => {
              const change = (patch) => set({ variables: form.variables.map((x, j) => (j === i ? { ...x, ...patch } : x)) });
              const name = ENV_PREFIX + v.name;
              return (
                <div key={v.key} className="env-row">
                  {v.stored ? (
                    <label className="field-label mono" htmlFor={ids + v.key}>
                      {v.name}
                    </label>
                  ) : (
                    <input className="mono" value={v.name} onChange={(e) => change({ name: e.target.value })} aria-label={t('ai.variableName')} placeholder={t('ai.variableName')} aria-invalid={!!errors['variable' + v.key] || undefined} disabled={busy} autoComplete="off" spellCheck={false} />
                  )}
                  {v.stored ? (
                    <SecretField id={ids + v.key} stored value={form.secrets[name] || ''} removed={form.removed.includes(name)} onChange={(x) => setSecret(name, x)} onRemove={(x) => setRemoved(name, x)} disabled={busy} />
                  ) : (
                    <div className="secret-field">
                      <input type="password" className="mono" value={v.value} onChange={(e) => change({ value: e.target.value })} aria-label={t('ai.variableValue')} placeholder={t('ai.variableValue')} disabled={busy} autoComplete="new-password" />
                      <button type="button" className="icon-button" onClick={() => set({ variables: form.variables.filter((_, j) => j !== i) })} disabled={busy} aria-label={t('ai.remove')} title={t('ai.remove')}>
                        <Icon name="trash" />
                      </button>
                    </div>
                  )}
                  <FieldError message={errors['variable' + v.key]} />
                </div>
              );
            })}
            <button type="button" className="button button-secondary button-sm" onClick={() => set({ variables: [...form.variables, { key: 'new' + Date.now(), name: '', value: '', stored: false }] })} disabled={busy}>
              <Icon name="plus" />
              {t('ai.addVariable')}
            </button>
          </fieldset>
        ) : null}
        <label className="checkbox-row">
          <input type="checkbox" checked={form.active} onChange={(e) => set({ active: e.target.checked })} disabled={busy} />
          <span>{t('ai.active')}</span>
        </label>
        {error ? <ErrorBanner error={error} dismissible={false} /> : null}
      </form>
    </Modal>
  );
}

export default AiConnectionModal;
