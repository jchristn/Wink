import { isNetwork } from '../shared/network';
import { SETTINGS_SECTIONS } from './settingsSections';

/** Sections the loaded settings actually contain (optional sections appear only when the server sends them). */
export function presentSections(settings) {
  return SETTINGS_SECTIONS.filter((s) => !s.optional || (settings && settings[s.key] !== undefined));
}

export function getPath(obj, path) {
  return path.split('.').reduce((o, k) => (o === null || o === undefined ? undefined : o[k]), obj);
}

export function setPath(obj, path, value) {
  const parts = path.split('.');
  const copy = Array.isArray(obj) ? obj.slice() : { ...obj };
  let cursor = copy;
  for (let i = 0; i < parts.length - 1; i += 1) {
    const k = parts[i];
    cursor[k] = Array.isArray(cursor[k]) ? cursor[k].slice() : { ...(cursor[k] || {}) };
    cursor = cursor[k];
  }
  cursor[parts[parts.length - 1]] = value;
  return copy;
}

export function isMasked(value) {
  return typeof value === 'string' && value.startsWith('****');
}

/** An http or https address, or with `kind` https, an https one (or http://127.0.0.1 for local tests). */
export function isAllowedUrl(value, kind = 'http') {
  let url;
  try {
    url = new URL(value);
  } catch {
    return false;
  }
  if (!url.hostname) return false;
  if (url.protocol === 'https:') return true;
  if (url.protocol !== 'http:') return false;
  return kind !== 'https' || url.hostname === '127.0.0.1';
}

/** Client-side checks that mirror the server's guard clauses. Returns { path: messageKey }. */
export function validateSettings(settings) {
  const errors = {};
  const need = (path, value) => {
    if (value === null || value === undefined || String(value).trim() === '') errors[path] = 'settings.errors.required';
  };
  for (const section of presentSections(settings)) {
    for (const f of section.fields) {
      if (f.showIf && !f.showIf(settings)) continue;
      const v = getPath(settings, f.path);
      if (f.required) need(f.path, v);
      if (f.type === 'networks' && (v || []).some((n) => n.trim() && !isNetwork(n.trim()))) errors[f.path] = 'discovery.badNetwork';
      if (f.type === 'number' && (v === '' || v === null || !Number.isFinite(Number(v)))) errors[f.path] = 'settings.errors.number';
      if (f.url && v && !errors[f.path] && !isAllowedUrl(String(v).trim(), f.url)) errors[f.path] = f.url === 'https' ? 'settings.errors.httpsUrl' : 'settings.errors.url';
    }
    for (const arr of section.arrays || []) {
      const items = getPath(settings, arr.path) || [];
      const names = new Set();
      items.forEach((item, i) => {
        for (const f of arr.itemFields) {
          const p = arr.path + '.' + i + '.' + f.name;
          if (f.required) need(p, item[f.name]);
          if (f.type === 'number' && !Number.isFinite(Number(item[f.name]))) errors[p] = 'settings.errors.number';
        }
        if (item.Name) {
          const lower = String(item.Name).toLowerCase();
          if (names.has(lower)) errors[arr.path + '.' + i + '.Name'] = 'settings.errors.duplicateName';
          names.add(lower);
        }
      });
    }
  }
  return errors;
}

/** Coerce numeric strings back to numbers and clamp to the declared range before sending. */
export function normalizeForSave(settings) {
  let out = settings;
  const clamp = (f, v) => {
    if (v === '' || v === null || v === undefined) return f.type === 'nullableNumber' ? null : v;
    let n = Number(v);
    if (!Number.isFinite(n)) return v;
    if (f.min !== undefined) n = Math.max(f.min, n);
    if (f.max !== undefined) n = Math.min(f.max, n);
    return f.float || f.step ? n : Math.trunc(n);
  };
  for (const section of presentSections(settings)) {
    for (const f of section.fields) {
      if (f.showIf && !f.showIf(settings)) continue;
      if (f.type === 'number' || f.type === 'nullableNumber') out = setPath(out, f.path, clamp(f, getPath(out, f.path)));
      if (f.type === 'select' && typeof f.options[0] === 'number') out = setPath(out, f.path, Number(getPath(out, f.path)));
      if (f.type === 'networks') out = setPath(out, f.path, (getPath(out, f.path) || []).map((n) => n.trim()).filter(Boolean));
      if (f.type === 'nullableText' || f.type === 'timeZone' || f.type === 'connection' || (f.type === 'secret' && f.nullable)) {
        const v = getPath(out, f.path);
        if (v === '') out = setPath(out, f.path, null);
      }
    }
    for (const arr of section.arrays || []) {
      const items = (getPath(out, arr.path) || []).map((item) => {
        const copy = { ...item };
        for (const f of arr.itemFields) {
          if (f.type === 'number' || f.type === 'nullableNumber') copy[f.name] = clamp(f, copy[f.name]);
          if ((f.type === 'nullableText' || (f.type === 'secret' && f.nullable)) && copy[f.name] === '') copy[f.name] = null;
        }
        return copy;
      });
      out = setPath(out, arr.path, items);
    }
  }
  return out;
}
