import * as SecureStore from 'expo-secure-store';

// The server address and session token live in the iOS Keychain or Android Keystore. They never move to another device.
const OPTIONS: SecureStore.SecureStoreOptions = { keychainAccessible: SecureStore.AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY };
const KEYS = { url: 'wink.server', token: 'wink.token', locale: 'wink.locale' } as const;

async function read(key: string): Promise<string | null> {
  try {
    return await SecureStore.getItemAsync(key, OPTIONS);
  } catch {
    return null;
  }
}

export async function readSession(): Promise<{ url: string | null; token: string | null }> {
  return { url: await read(KEYS.url), token: await read(KEYS.token) };
}

export async function writeSession(url: string, token: string): Promise<void> {
  await SecureStore.setItemAsync(KEYS.url, url, OPTIONS);
  await SecureStore.setItemAsync(KEYS.token, token, OPTIONS);
}

/** Forget the token. The server address stays so the next sign-in is shorter. */
export async function clearToken(): Promise<void> {
  try {
    await SecureStore.deleteItemAsync(KEYS.token, OPTIONS);
  } catch {
    // Already absent.
  }
}

export function readLocale(): Promise<string | null> {
  return read(KEYS.locale);
}

export function writeLocale(code: string): Promise<void> {
  return SecureStore.setItemAsync(KEYS.locale, code, OPTIONS);
}
