import * as SecureStore from 'expo-secure-store';

// The server address, session token, and settings live in the iOS Keychain or Android Keystore. They never move to
// another device. Passwords are never stored.
const OPTIONS: SecureStore.SecureStoreOptions = { keychainAccessible: SecureStore.AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY };
const KEYS = { url: 'wink.server', token: 'wink.token', email: 'wink.email' } as const;

/** Settings that are not secret. */
export const PREF_KEYS = { locale: 'wink.locale', theme: 'wink.theme', sidebar: 'wink.sidebar', lock: 'wink.lock', wallRows: 'wink.wallRows', wallColumns: 'wink.wallColumns', wallRotate: 'wink.wallRotate', autoRefresh: 'wink.autoRefresh', alertDevice: 'wink.alertDevice', alertsOff: 'wink.alertsOff', alertsHint: 'wink.alertsHint', videoQuality: 'wink.videoQuality' } as const;

async function read(key: string): Promise<string | null> {
  try {
    return await SecureStore.getItemAsync(key, OPTIONS);
  } catch {
    return null;
  }
}

export async function readSession(): Promise<{ url: string | null; token: string | null; email: string | null }> {
  const [url, token, email] = await Promise.all([read(KEYS.url), read(KEYS.token), read(KEYS.email)]);
  return { url, token, email };
}

export async function writeSession(url: string, token: string, email: string): Promise<void> {
  await SecureStore.setItemAsync(KEYS.url, url, OPTIONS);
  await SecureStore.setItemAsync(KEYS.token, token, OPTIONS);
  await SecureStore.setItemAsync(KEYS.email, email, OPTIONS);
}

/** Forget the token. The server address and email stay so the next sign-in is shorter. */
export async function clearToken(): Promise<void> {
  try {
    await SecureStore.deleteItemAsync(KEYS.token, OPTIONS);
  } catch {
    // Already absent.
  }
}

export function readPref<T extends string>(key: string): Promise<T | null> {
  return read(key) as Promise<T | null>;
}

/** Keep a setting. When that fails, the setting still applies until the app closes. */
export async function writePref(key: string, value: string): Promise<void> {
  try {
    await SecureStore.setItemAsync(key, value, OPTIONS);
  } catch {
    // Kept in memory only.
  }
}

/** Forget a setting. */
export async function removePref(key: string): Promise<void> {
  try {
    await SecureStore.deleteItemAsync(key, OPTIONS);
  } catch {
    // Already absent.
  }
}
