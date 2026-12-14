import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { AppState } from 'react-native';
import { ApiError, WinkClient, normalizeBaseUrl } from '@dashboard/shared/client';
import type { Principal } from '@dashboard/shared/types';
import i18n from '@/i18n';
import { clearToken, readSession, writeSession } from '@/storage/session';

interface Session {
  url: string;
  token: string;
  principal: Principal;
}

/** `unreachable` means that a saved session could not be checked because the server did not answer. */
export type AuthStatus = 'loading' | 'signedOut' | 'unreachable' | 'signedIn';

interface AuthValue {
  status: AuthStatus;
  principal: Principal | null;
  serverUrl: string;
  /** Email of the last sign-in. */
  email: string;
  client: WinkClient | null;
  /** Translation key of the reason the last session ended, if there is one. */
  notice: string | null;
  signIn: (url: string, email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
  /**
   * Work that sign-out waits for while the session still works, such as removing this phone from alerts. A task that
   * fails does not stop the sign-out. Returns a function that removes the task.
   */
  addSignOutTask: (task: SignOutTask) => () => void;
  /** Change the password and stay signed in on this device. Every other device is signed out. */
  changePassword: (current: string, next: string) => Promise<void>;
  retry: () => Promise<void>;
  /** The person closed the request to change the first password. It returns at the next sign-in. */
  passwordPromptClosed: boolean;
  closePasswordPrompt: () => void;
}

/** Runs before sign-out ends the session, with the client of that session. */
export type SignOutTask = (client: WinkClient) => Promise<void>;

const AuthContext = createContext<AuthValue | null>(null);
const REFRESH_BEFORE_MS = 30 * 60000;

/** Holds the session. The password is never stored, and the token is kept in the device's secure storage. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading');
  const [serverUrl, setServerUrl] = useState('');
  const [email, setEmail] = useState('');
  const [session, setSession] = useState<Session | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [passwordPromptClosed, setPasswordPromptClosed] = useState(false);

  const end = useCallback(async (reason: string | null) => {
    setSession(null);
    setNotice(reason);
    setStatus('signedOut');
    await clearToken();
  }, []);

  const restore = useCallback(async () => {
    setNotice(null);
    const saved = await readSession();
    if (saved.url) setServerUrl(saved.url);
    if (saved.email) setEmail(saved.email);
    if (!saved.url || !saved.token) return setStatus('signedOut');
    try {
      const principal = await new WinkClient(saved.url, saved.token).whoAmI();
      setSession({ url: saved.url, token: saved.token, principal });
      setStatus('signedIn');
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) await end('login.errors.sessionExpired');
      else setStatus('unreachable');
    }
  }, [end]);

  useEffect(() => {
    restore();
  }, [restore]);

  const signIn = useCallback(async (url: string, address: string, password: string) => {
    const base = normalizeBaseUrl(url);
    const { Token } = await new WinkClient(base).signIn({ email: address, password });
    const principal = await new WinkClient(base, Token).whoAmI();
    await writeSession(base, Token, address);
    setServerUrl(base);
    setEmail(address);
    setNotice(null);
    setPasswordPromptClosed(false);
    setSession({ url: base, token: Token, principal });
    setStatus('signedIn');
  }, []);

  // A late answer to an old token must not end the session that replaced it.
  const current = useRef(session);
  const replacing = useRef(false);
  useEffect(() => {
    current.current = session;
  }, [session]);
  const client = useMemo(() => {
    if (!session) return null;
    const rejected = () => {
      if (!replacing.current && current.current?.token === session.token) void end('login.errors.sessionExpired');
    };
    // The client calls this after a request, never while rendering.
    // eslint-disable-next-line react-hooks/refs
    return new WinkClient(session.url, session.token, { locale: i18n.language, onUnauthorized: rejected });
  }, [session, end]);

  const changePassword = useCallback(
    async (currentPassword: string, next: string) => {
      if (!client) return;
      replacing.current = true;
      try {
        await client.changePassword(currentPassword, next);
        await signIn(serverUrl, email, next).catch(() => end('account.changed'));
      } finally {
        replacing.current = false;
      }
    },
    [client, signIn, serverUrl, email, end]
  );

  const signOutTasks = useRef(new Set<SignOutTask>());
  const addSignOutTask = useCallback((task: SignOutTask) => {
    signOutTasks.current.add(task);
    return () => void signOutTasks.current.delete(task);
  }, []);
  const signOut = useCallback(async () => {
    if (client) await Promise.all([...signOutTasks.current].map((task) => task(client).catch(() => undefined)));
    await client?.signOut().catch(() => undefined);
    await end(null);
  }, [client, end]);

  // Renew the token when the app comes to the front and little of the session is left.
  useEffect(() => {
    const subscription = AppState.addEventListener('change', async (state) => {
      const s = current.current;
      if (state !== 'active' || !s?.principal.ExpiresUtc) return;
      if (new Date(s.principal.ExpiresUtc).getTime() - Date.now() > REFRESH_BEFORE_MS) return;
      try {
        const next = await new WinkClient(s.url, s.token).refreshToken();
        const saved = await readSession();
        await writeSession(s.url, next.Token, saved.email ?? '');
        setSession({ ...s, token: next.Token, principal: { ...s.principal, ExpiresUtc: next.ExpiresUtc } });
      } catch {
        // The next request reports an expired session.
      }
    });
    return () => subscription.remove();
  }, []);

  const closePasswordPrompt = useCallback(() => setPasswordPromptClosed(true), []);
  const value = useMemo<AuthValue>(
    () => ({ status, principal: session?.principal ?? null, serverUrl, email, client, notice, signIn, signOut, addSignOutTask, changePassword, retry: restore, passwordPromptClosed, closePasswordPrompt }),
    [status, session, serverUrl, email, client, notice, signIn, signOut, addSignOutTask, changePassword, restore, passwordPromptClosed, closePasswordPrompt]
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
