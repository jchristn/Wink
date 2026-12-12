// State of the AI connection form, and what it sends. Kept apart from the form so it can be tested.
import { ENV_PREFIX, isEnvironmentName, isFieldShown, isSecretField } from '../shared/ai';

/** Form values for a new connection, or for an existing one. Stored secrets are known by name only. */
export function startConnection(connection, providers) {
  const provider = connection ? connection.Provider : providers.length ? providers[0].Provider : '';
  const known = ((providers.find((p) => p.Provider === provider) || {}).Fields || []).map((f) => f.Name);
  return {
    provider,
    name: connection ? connection.Name : '',
    model: (connection && connection.Model) || '',
    active: connection ? connection.Active : true,
    values: connection ? { ...connection.Fields } : {},
    secrets: {},
    removed: [],
    variables: ((connection && connection.SecretNames) || []).filter((n) => n.startsWith(ENV_PREFIX) && !known.includes(n)).map((n) => ({ key: n, name: n.slice(ENV_PREFIX.length), value: '', stored: true }))
  };
}

function shownFields(form, provider) {
  return provider.Fields.filter((f) => isFieldShown(f, form.values, provider.Fields));
}

/** Translation keys of what is wrong, by field. Empty when the form can be saved. */
export function checkConnection(form, provider, stored = []) {
  const errors = {};
  for (const f of shownFields(form, provider)) {
    const value = isSecretField(f) ? form.secrets[f.Name] || (stored.includes(f.Name) && !form.removed.includes(f.Name) ? 'stored' : '') : form.values[f.Name] || f.Default;
    if (f.Required && !String(value || '').trim()) errors[f.Name] = 'form.required';
    else if (f.Type === 'Url' && form.values[f.Name] && !/^https?:\/\/[^\s/]+/i.test(form.values[f.Name].trim())) errors[f.Name] = 'ai.badUrl';
  }
  const taken = new Set(form.variables.filter((v) => v.stored).map((v) => v.name));
  for (const v of form.variables.filter((x) => !x.stored && (x.name || x.value))) {
    if (!isEnvironmentName(v.name)) errors['variable' + v.key] = 'ai.badVariable';
    else if (taken.has(v.name)) errors['variable' + v.key] = 'ai.usedVariable';
    taken.add(v.name);
  }
  return errors;
}

/**
 * Body for the server. Only secrets that were typed or removed are in it, so the others stay. Fields that do not apply to
 * the choices made are left out.
 */
export function buildConnection(form, provider) {
  const fields = {};
  const secrets = {};
  for (const f of shownFields(form, provider)) {
    const value = String(form.values[f.Name] ?? f.Default ?? '').trim();
    if (!isSecretField(f) && value) fields[f.Name] = value;
  }
  for (const [name, value] of Object.entries(form.secrets)) if (value) secrets[name] = value;
  for (const name of form.removed) secrets[name] = null;
  for (const v of form.variables) if (!v.stored && v.name && v.value) secrets[ENV_PREFIX + v.name] = v.value;
  return { Name: form.name.trim() || provider.Name, Provider: form.provider, Model: form.model.trim() || null, Active: form.active, Fields: fields, Secrets: secrets };
}
