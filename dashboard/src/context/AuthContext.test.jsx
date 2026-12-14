import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { act, renderHook, waitFor } from '@testing-library/react';
import { AuthProvider, useAuth } from './AuthContext';
import { STORAGE_KEYS } from '../utils/storage';
import { announceRenewed } from '../utils/sessionShare';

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
const signIn = { email: 'sam@example.com', password: 'a-long-password' };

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

it('sends everything to its own address, also when an older version saved the server', async () => {
  localStorage.setItem('wink.serverUrl', JSON.stringify('http://10.0.0.5:8800'));
  const auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: false }));
  expect(fetch.mock.calls.every(([url]) => url.startsWith(window.location.origin + '/'))).toBe(true);
  expect(auth.current.apiClient.mediaUrl({ Url: '/api/v1/media/x/clip.mp4' })).toBe(window.location.origin + '/api/v1/media/x/clip.mp4');
});

it('ends the session on the server at sign-out', async () => {
  const auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: true }));
  await act(() => auth.current.logout());
  expect(fetch.mock.calls.some(([url, init]) => url === window.location.origin + '/v1.0/token' && init.method === 'DELETE')).toBe(true);
  expect(localStorage.getItem(STORAGE_KEYS.token)).toBeNull();
});

it('signs in a new window from an open tab, and signs both out together', async () => {
  const first = await open();
  await act(() => first.current.login({ ...signIn, remember: false }));
  sessionStorage.clear();
  const second = await open();
  expect(second.current.isAuthenticated).toBe(true);
  expect(second.current.principal.PrincipalName).toBe('sam');
  expect(sessionStorage.getItem(STORAGE_KEYS.token)).toContain('secret-token');
  await act(() => first.current.logout());
  await waitFor(() => expect(second.current.isAuthenticated).toBe(false));
  expect(second.current.restoreError).toBeNull();
});

it('shows the sign-in page when no other tab is signed in', async () => {
  const auth = await open();
  expect(auth.current.isAuthenticated).toBe(false);
});

it('follows another tab that renewed the session', async () => {
  const auth = await open();
  await act(() => auth.current.login({ ...signIn, remember: false }));
  announceRenewed('renewed-token', 'other-token');
  await new Promise((r) => setTimeout(r, 50));
  expect(sessionStorage.getItem(STORAGE_KEYS.token)).toContain('secret-token');
  announceRenewed('renewed-token', 'secret-token');
  await waitFor(() => expect(sessionStorage.getItem(STORAGE_KEYS.token)).toContain('renewed-token'));
  expect(auth.current.isAuthenticated).toBe(true);
});
