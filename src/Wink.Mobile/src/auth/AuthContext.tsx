import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { AppState } from 'react-native';
import { can } from '@dashboard/shared/access';
import { ApiError, WinkClient, normalizeBaseUrl } from '@dashboard/shared/client';
import type { Operation, Principal, ResourceType, SignInDetails } from '@dashboard/shared/types';
import i18n from '@/i18n';
import { clearToken, readSession, writeSession } from '@/storage/session';

interface Session {
  url: string;
  token: string;
  principal: Principal;
}

interface AuthValue {
  isLoading: boolean;
  principal: Principal | null;
  serverUrl: string;
  client: WinkClient | null;
  /** Translation key of the reason the last session ended, if there is one. */
  notice: string | null;
  can: (type: ResourceType, operation: Operation, id?: string | null) => boolean;
  signIn: (url: string, details: SignInDetails) => Promise<void>;
  signOut: () => Promise<void>;
  retry: () => Promise<void>;
}

const AuthContext = createContext<AuthValue | null>(null);
const REFRESH_BEFORE_MS = 30 * 60000;

/** Holds the session. The password is never stored, and the token is kept in the device's secure storage. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [isLoading, setIsLoading] = useState(true);
  const [serverUrl, setServerUrl] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const end = useCallback(async (reason: string | null) => {
    setSession(null);
    setNotice(reason);
    await clearToken();
  }, []);

  const restore = useCallback(async () => {
    setIsLoading(true);
    setNotice(null);
    const saved = await readSession();
    if (saved.url) setServerUrl(saved.url);
    try {
      if (saved.url && saved.token) {
        const principal = await new WinkClient(saved.url, saved.token).whoAmI();
        setSession({ url: saved.url, token: saved.token, principal });
      }
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) await end('login.errors.sessionExpired');
      else setNotice('login.errors.restoreUnreachable');
    } finally {
      setIsLoading(false);
    }
  }, [end]);

  useEffect(() => {
    restore();
  }, [restore]);

  const signIn = useCallback(async (url: string, details: SignInDetails) => {
    const base = normalizeBaseUrl(url);
    const { Token } = await new WinkClient(base).signIn(details);
    const principal = await new WinkClient(base, Token).whoAmI();
    await writeSession(base, Token);
    setServerUrl(base);
    setNotice(null);
    setSession({ url: base, token: Token, principal });
  }, []);

  const client = useMemo(
    () => (session ? new WinkClient(session.url, session.token, { locale: i18n.language, onUnauthorized: () => void end('login.errors.sessionExpired') }) : null),
    [session, end]
  );

  const signOut = useCallback(async () => {
    await client?.signOut().catch(() => undefined);
    await end(null);
  }, [client, end]);

  // Renew the token when the app comes to the front and little of the session is left.
  const current = useRef(session);
  useEffect(() => {
    current.current = session;
  }, [session]);
  useEffect(() => {
    const subscription = AppState.addEventListener('change', async (state) => {
      const s = current.current;
      if (state !== 'active' || !s?.principal.ExpiresUtc) return;
      if (new Date(s.principal.ExpiresUtc).getTime() - Date.now() > REFRESH_BEFORE_MS) return;
      try {
        const next = await new WinkClient(s.url, s.token).refreshToken();
        await writeSession(s.url, next.Token);
        setSession({ ...s, token: next.Token, principal: { ...s.principal, ExpiresUtc: next.ExpiresUtc } });
      } catch {
        // The next request reports an expired session.
      }
    });
    return () => subscription.remove();
  }, []);

  const value = useMemo<AuthValue>(
    () => ({
      isLoading,
      principal: session?.principal ?? null,
      serverUrl,
      client,
      notice,
      can: (type, operation, id = null) => can(session?.principal ?? null, type, operation, id),
      signIn,
      signOut,
      retry: restore,
    }),
    [isLoading, session, serverUrl, client, notice, signIn, signOut, restore]
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth must be used within an AuthProvider');
  return value;
}

/** The API client. Only for screens that need a signed-in person. */
export function useClient(): WinkClient {
  const { client } = useAuth();
  if (!client) throw new Error('useClient must be used while signed in');
  return client;
}
