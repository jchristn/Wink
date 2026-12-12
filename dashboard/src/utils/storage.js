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

export const STORAGE_KEYS = {
  serverUrl: 'wink.serverUrl',
  token: 'wink.session',
  appearance: 'wink.appearance',
  sidebarCollapsed: 'wink.sidebarCollapsed',
  explorerHistory: 'wink.explorer.history',
  explorerSelected: 'wink.explorer.selected',
  columns: (table) => 'wink.columns.' + table,
  pageSize: (table) => 'wink.pageSize.' + table
};
