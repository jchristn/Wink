import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { act, renderHook, waitFor } from '@testing-library/react';
import { AuthProvider, useAuth } from './AuthContext';
import { STORAGE_KEYS } from '../utils/storage';

let valid;
beforeEach(() => {
  valid = true;
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url, init) => {
      const json = (status, body) => new Response(JSON.stringify(body), { status });
      if (url.endsWith('/v1.0/token') && init.method === 'POST') return json(201, { Token: 'secret-token' });
      if (!valid) return json(401, { Error: 'AuthenticationFailed' });
      if (url.endsWith('/v1.0/token/details')) return json(200, { PrincipalName: 'sam', PasswordIsDefault: false });
      return new Response(null, { status: 204 });
    })
  );
});
afterEach(() => vi.unstubAllGlobals());

const open = async () => {
  const { result } = renderHook(() => useAuth(), { wrapper: AuthProvider });
  await waitFor(() => expect(result.current.isLoading).toBe(false));
  return result;
};
const signIn = { url: 'http://s:8800/', email: 'sam@example.com', password: 'a-long-password' };

it('keeps the token for the tab, or for good with "Stay signed in", and never the password', async () => {
  const auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: false }));
  expect(auth.current.isAuthenticated).toBe(true);
  expect(localStorage.getItem(STORAGE_KEYS.token)).toBeNull();
  expect(sessionStorage.getItem(STORAGE_KEYS.token)).toContain('secret-token');
  const reloaded = await open();
  expect(reloaded.current.isAuthenticated).toBe(true);
  await act(() => auth.current.login({ ...signIn, remember: true }));
  expect(sessionStorage.getItem(STORAGE_KEYS.token)).toBeNull();
  const stored = JSON.stringify({ ...localStorage });
  expect(stored).toContain('secret-token');
  expect(stored).not.toContain(signIn.password);
});

it('restores a session, and forgets it when the server rejects it', async () => {
  let auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: true }));
  auth = await open();
  expect(auth.current.principal.PrincipalName).toBe('sam');
  valid = false;
  await act(() => auth.current.apiClient.getServerInfo().catch(() => undefined));
  expect(auth.current.isAuthenticated).toBe(false);
  expect(localStorage.getItem(STORAGE_KEYS.token)).toBeNull();
  expect(auth.current.restoreError).toBe('login.errors.sessionExpired');
});

it('ends the session on the server at sign-out', async () => {
  const auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: true }));
  await act(() => auth.current.logout());
  expect(fetch.mock.calls.some(([url, init]) => url === 'http://s:8800/v1.0/token' && init.method === 'DELETE')).toBe(true);
  expect(localStorage.getItem(STORAGE_KEYS.token)).toBeNull();
});
