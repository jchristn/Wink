import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import { ApiError, DEFAULT_SERVER_URL, WinkClient, normalizeBaseUrl } from '../shared/client';
import { can, canTenantWide } from '../shared/access';
import { STORAGE_KEYS, readStorage, removeStorage, writeStorage } from '../utils/storage';
import i18n from '../i18n';

const AuthContext = createContext(null);

// Ask for a new token when less than this much of the session is left.
const REFRESH_BEFORE_MS = 10 * 60000;
const REFRESH_CHECK_MS = 60000;

/**
 * Session handling:
 * - The server URL is always remembered in localStorage.
 * - The password is never kept. The session token is written to localStorage only with "Stay signed in", and is removed on
 *   sign-out and when the server rejects it.
 * - The token is renewed while the dashboard is open.
 */
export function AuthProvider({ children }) {
  const [serverUrl, setServerUrl] = useState(() => readStorage(STORAGE_KEYS.serverUrl, DEFAULT_SERVER_URL) || DEFAULT_SERVER_URL);
  const [token, setToken] = useState(null);
  const [principal, setPrincipal] = useState(null);
  const [tenantId, setTenantId] = useState(null);
  const [isLoading, setIsLoading] = useState(true);
  const [restoreError, setRestoreError] = useState(null);
  const [hasSavedSession, setHasSavedSession] = useState(() => !!readStorage(STORAGE_KEYS.token, null));
  const remembered = useRef(hasSavedSession);

  const [language, setLanguage] = useState(i18n.language);
  useEffect(() => {
    const onChange = (lng) => setLanguage(lng);
    i18n.on('languageChanged', onChange);
    return () => i18n.off('languageChanged', onChange);
  }, []);

  const forget = useCallback((reason = null) => {
    removeStorage(STORAGE_KEYS.token);
    setHasSavedSession(false);
    remembered.current = false;
    setToken(null);
    setPrincipal(null);
    setTenantId(null);
    setRestoreError(reason);
  }, []);

  const signedIn = !!principal;
  const apiClient = useMemo(
    () => (signedIn && token ? new WinkClient(serverUrl, token, { locale: language, tenantId, onUnauthorized: () => forget('login.errors.sessionExpired') }) : null),
    [signedIn, serverUrl, token, language, tenantId, forget]
  );

  const restore = useCallback(async () => {
    const savedUrl = readStorage(STORAGE_KEYS.serverUrl, DEFAULT_SERVER_URL) || DEFAULT_SERVER_URL;
    const savedToken = readStorage(STORAGE_KEYS.token, null);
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
      remembered.current = true;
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

  const login = useCallback(async ({ url, email, password, tenantId: signInTenant, remember }) => {
    const normalized = normalizeBaseUrl(url);
    const session = await new WinkClient(normalized).signIn({ email, password, tenantId: signInTenant });
    const who = await new WinkClient(normalized, session.Token).whoAmI();
    writeStorage(STORAGE_KEYS.serverUrl, normalized);
    if (remember) writeStorage(STORAGE_KEYS.token, session.Token);
    else removeStorage(STORAGE_KEYS.token);
    remembered.current = !!remember;
    setHasSavedSession(!!remember);
    setRestoreError(null);
    setTenantId(null);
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

  const switchTenant = useCallback(
    async (id) => {
      const who = await new WinkClient(serverUrl, token, { tenantId: id }).whoAmI();
      setTenantId(id);
      setPrincipal(who);
    },
    [serverUrl, token]
  );

  const expires = principal && principal.ExpiresUtc;
  useEffect(() => {
    if (!expires || !token) return undefined;
    const timer = setInterval(async () => {
      if (new Date(expires).getTime() - Date.now() > REFRESH_BEFORE_MS) return;
      try {
        const next = await new WinkClient(serverUrl, token).refreshToken();
        if (remembered.current) writeStorage(STORAGE_KEYS.token, next.Token);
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
      isAdmin: !!(principal && principal.IsAdmin),
      principal,
      can: (type, operation, id) => can(principal, type, operation, id),
      canTenantWide: (type, operation) => canTenantWide(principal, type, operation),
      serverUrl,
      apiClient,
      restoreError,
      hasSavedSession,
      login,
      logout,
      forget,
      restore,
      refreshPrincipal,
      switchTenant
    }),
    [signedIn, principal, isLoading, serverUrl, apiClient, restoreError, hasSavedSession, login, logout, forget, restore, refreshPrincipal, switchTenant]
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
