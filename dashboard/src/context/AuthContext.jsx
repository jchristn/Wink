import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, WinkClient, normalizeBaseUrl } from '../shared/client';
import { defaultServerUrl } from '../utils/serverUrl';
import { STORAGE_KEYS, readStorage, readToken, removeToken, writeStorage, writeToken } from '../utils/storage';
import i18n from '../i18n';

const AuthContext = createContext(null);

// Ask for a new token when less than this much of the session is left.
const REFRESH_BEFORE_MS = 10 * 60000;
const REFRESH_CHECK_MS = 60000;

/**
 * Session handling:
 * - The server URL is always remembered in localStorage.
 * - The password is never kept. The session token is kept for this tab, or in localStorage with "Stay signed in", and is
 *   removed on sign-out and when the server rejects it.
 * - The token is renewed while the dashboard is open.
 */
export function AuthProvider({ children }) {
  const [serverUrl, setServerUrl] = useState(() => readStorage(STORAGE_KEYS.serverUrl, null) || defaultServerUrl());
  const [token, setToken] = useState(null);
  const [principal, setPrincipal] = useState(null);
  const [isLoading, setIsLoading] = useState(true);
  const [restoreError, setRestoreError] = useState(null);
  const [hasSavedSession, setHasSavedSession] = useState(() => !!readToken());
  const remembered = useRef(readStorage(STORAGE_KEYS.token, null) !== null);

  const [language, setLanguage] = useState(i18n.language);
  useEffect(() => {
    const onChange = (lng) => setLanguage(lng);
    i18n.on('languageChanged', onChange);
    return () => i18n.off('languageChanged', onChange);
  }, []);

  const forget = useCallback((reason = null) => {
    removeToken();
    setHasSavedSession(false);
    remembered.current = false;
    setToken(null);
    setPrincipal(null);
    setRestoreError(reason);
  }, []);

  const signedIn = !!principal;
  const apiClient = useMemo(
    () => (signedIn && token ? new WinkClient(serverUrl, token, { locale: language, onUnauthorized: () => forget('login.errors.sessionExpired') }) : null),
    [signedIn, serverUrl, token, language, forget]
  );

  const restore = useCallback(async () => {
    const savedUrl = readStorage(STORAGE_KEYS.serverUrl, null) || defaultServerUrl();
    const savedToken = readToken();
    if (!savedToken) {
      setIsLoading(false);
      return;
    }
    setIsLoading(true);
    setRestoreError(null);
    try {
      const who = await new WinkClient(savedUrl, savedToken).whoAmI();
      setServerUrl(savedUrl);
      setToken(savedToken);
      setPrincipal(who);
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) forget('login.errors.sessionExpired');
      else setRestoreError('login.errors.restoreUnreachable');
    } finally {
      setIsLoading(false);
    }
  }, [forget]);

  useEffect(() => {
    restore();
  }, [restore]);

  const login = useCallback(async ({ url, email, password, remember }) => {
    const normalized = normalizeBaseUrl(url);
    const session = await new WinkClient(normalized).signIn({ email, password });
    const who = await new WinkClient(normalized, session.Token).whoAmI();
    writeStorage(STORAGE_KEYS.serverUrl, normalized);
    writeToken(session.Token, remember);
    remembered.current = !!remember;
    setHasSavedSession(true);
    setRestoreError(null);
    setServerUrl(normalized);
    setToken(session.Token);
    setPrincipal(who);
  }, []);

  const logout = useCallback(async () => {
    const client = apiClient;
    forget();
    try {
      if (client) await client.signOut();
    } catch {
      // The session expires on its own when the server cannot be reached.
    }
  }, [apiClient, forget]);

  const refreshPrincipal = useCallback(async () => {
    if (!apiClient) return null;
    const who = await apiClient.whoAmI();
    setPrincipal(who);
    return who;
  }, [apiClient]);

  const expires = principal && principal.ExpiresUtc;
  useEffect(() => {
    if (!expires || !token) return undefined;
    const timer = setInterval(async () => {
      if (new Date(expires).getTime() - Date.now() > REFRESH_BEFORE_MS) return;
      try {
        const next = await new WinkClient(serverUrl, token).refreshToken();
        writeToken(next.Token, remembered.current);
        setToken(next.Token);
        setPrincipal((p) => (p ? { ...p, ExpiresUtc: next.ExpiresUtc, SessionId: next.SessionId } : p));
      } catch {
        // Try again on the next check. The session ends with a message if it expires first.
      }
    }, REFRESH_CHECK_MS);
    return () => clearInterval(timer);
  }, [expires, token, serverUrl]);

  const value = useMemo(
    () => ({
      isAuthenticated: signedIn,
      isLoading,
      principal,
      serverUrl,
      apiClient,
      restoreError,
      hasSavedSession,
      login,
      logout,
      forget,
      restore,
      refreshPrincipal
    }),
    [signedIn, principal, isLoading, serverUrl, apiClient, restoreError, hasSavedSession, login, logout, forget, restore, refreshPrincipal]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within an AuthProvider');
  return ctx;
}

/** For tests: provide a fixed auth value without the restore flow. */
export function TestAuthProvider({ value, children }) {
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export default AuthContext;
