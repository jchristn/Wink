// Safe wrappers around localStorage. Storage can be unavailable (private mode, blocked site
// data), so every access is guarded and the dashboard keeps working without it.

export function readStorage(key, fallback = null) {
  try {
    const raw = localStorage.getItem(key);
    if (raw === null) return fallback;
    return JSON.parse(raw);
  } catch {
    return fallback;
  }
}

export function writeStorage(key, value) {
  try {
    if (value === undefined || value === null) localStorage.removeItem(key);
    else localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Ignore quota and availability errors.
  }
}

export function removeStorage(key) {
  try {
    localStorage.removeItem(key);
  } catch {
    // Ignore.
  }
}

/** The saved session: kept for good with "Stay signed in", otherwise until this tab closes, so a reload does not sign out. */
export function readToken() {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEYS.token) ?? sessionStorage.getItem(STORAGE_KEYS.token));
  } catch {
    return null;
  }
}

export function writeToken(token, remember) {
  removeToken();
  try {
    (remember ? localStorage : sessionStorage).setItem(STORAGE_KEYS.token, JSON.stringify(token));
  } catch {
    // Ignore quota and availability errors.
  }
}

export function removeToken() {
  removeStorage(STORAGE_KEYS.token);
  try {
    sessionStorage.removeItem(STORAGE_KEYS.token);
  } catch {
    // Ignore.
  }
}

export const STORAGE_KEYS = {
  token: 'wink.session',
  appearance: 'wink.appearance',
  sidebarCollapsed: 'wink.sidebarCollapsed',
  autoRefresh: 'wink.autoRefresh',
  explorerHistory: 'wink.explorer.history',
  explorerSelected: 'wink.explorer.selected',
  columns: (table) => 'wink.columns.' + table,
  pageSize: (table) => 'wink.pageSize.' + table
};
