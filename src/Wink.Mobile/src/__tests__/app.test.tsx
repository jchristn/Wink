import { act, renderRouter, screen, fireEvent, waitFor } from 'expo-router/testing-library';
import i18n, { pickLocale } from '@/i18n';
import { formatLength } from '@/i18n/format';

const secure = jest.requireMock('expo-secure-store') as { __store: Map<string, string> };
const calls: { method: string; url: string; auth?: string; body?: string }[] = [];
let tokenValid = true;

const event = { Id: 'evt_1', CameraId: 'cam_1', EventType: 'Motion', StartUtc: '2026-12-12T10:00:00Z', EndUtc: null, Score: 40, Message: null, Summary: 'A person at the door.', SnapshotUrl: '/api/v1/media/t/snapshot.jpg', Acknowledged: false };
const page = (items: unknown[]) => ({ Objects: items, TotalRecords: items.length, EndOfResults: true, ContinuationToken: null });

function answer(method: string, path: string): [number, unknown] {
  if (path === '/v1.0/token' && method === 'POST') return [201, { Token: 'secret-token' }];
  if (path === '/v1.0/api/health') return [200, { Status: 'Healthy', Version: '9.8.7' }];
  if (!tokenValid) return [401, { Error: 'AuthenticationFailed' }];
  if (path === '/v1.0/token/details') return [200, { PrincipalName: 'sam@example.com', TenantName: 'Home', IsAdmin: false, IsTenantAdmin: true, Permissions: [], ExpiresUtc: null }];
  if (path === '/api/v1/cameras') return [200, page([{ Id: 'cam_1', Name: 'Front door', Location: 'Porch', Status: 'Online' }])];
  if (path === '/api/v1/events') return [200, page([event])];
  if (path === '/api/v1/events/evt_1') return [200, event];
  if (path === '/api/v1/events/evt_1/acknowledged') return [200, { ...event, Acknowledged: true, AcknowledgedBy: 'sam@example.com', AcknowledgedUtc: '2026-12-12T11:00:00Z' }];
  return [204, null];
}

beforeEach(() => {
  secure.__store.clear();
  calls.length = 0;
  tokenValid = true;
  global.fetch = jest.fn(async (url: string, init: RequestInit) => {
    const { pathname } = new URL(url);
    calls.push({ method: String(init.method), url, auth: (init.headers as Record<string, string>).Authorization, body: init.body as string });
    const [status, body] = answer(String(init.method), pathname);
    return { ok: status < 400, status, text: async () => (body ? JSON.stringify(body) : ''), headers: { get: () => null } };
  }) as unknown as typeof fetch;
});

const signedIn = () => {
  secure.__store.set('wink.server', 'http://10.0.0.5:8800');
  secure.__store.set('wink.token', 'secret-token');
};

describe('signing in', () => {
  it('asks for a server, warns about plain HTTP, and keeps the token but not the password', async () => {
    await renderRouter('./src/app');
    await fireEvent.changeText(await screen.findByTestId('server-url'), 'http://10.0.0.5:8800/');
    expect(screen.getByTestId('insecure-url-warning')).toBeTruthy();
    await fireEvent.changeText(screen.getByTestId('sign-in-email'), 'sam@example.com');
    await fireEvent.changeText(screen.getByTestId('sign-in-password'), 'a-long-password');
    await fireEvent.press(screen.getByRole('button', { name: 'Sign in' }));
    expect(await screen.findByText('Front door')).toBeTruthy();
    expect(secure.__store.get('wink.server')).toBe('http://10.0.0.5:8800');
    expect(secure.__store.get('wink.token')).toBe('secret-token');
    expect([...secure.__store.values()].join()).not.toContain('a-long-password');
  });

  it('returns to sign-in with a reason when the saved session has ended', async () => {
    signedIn();
    tokenValid = false;
    await renderRouter('./src/app');
    expect(await screen.findByText('Your session has ended. Sign in again.')).toBeTruthy();
    expect(secure.__store.has('wink.token')).toBe(false);
  });

  it('does not open a signed-in screen from a link without a session', async () => {
    await renderRouter('./src/app', { initialUrl: '/event/evt_1' });
    expect(await screen.findByTestId('sign-in-email')).toBeTruthy();
    expect(calls).toHaveLength(0);
  });
});

describe('signed in', () => {
  it('reviews an event', async () => {
    signedIn();
    await renderRouter('./src/app', { initialUrl: '/event/evt_1' });
    expect(await screen.findByText('A person at the door.')).toBeTruthy();
    await fireEvent.press(screen.getByRole('button', { name: 'Mark as reviewed' }));
    expect(await screen.findByRole('button', { name: 'Mark as not reviewed' })).toBeTruthy();
    expect(calls.find((c) => c.method === 'PUT')).toMatchObject({ auth: 'Bearer secret-token', body: '{"Acknowledged":true}' });
  });

  it('signs out on the server and forgets the token', async () => {
    signedIn();
    await renderRouter('./src/app', { initialUrl: '/settings' });
    expect(await screen.findByText('9.8.7')).toBeTruthy();
    await fireEvent.press(await screen.findByRole('button', { name: 'Sign out' }));
    await waitFor(() => expect(secure.__store.has('wink.token')).toBe(false));
    expect(calls.some((c) => c.method === 'DELETE' && c.url.endsWith('/v1.0/token'))).toBe(true);
    expect(await screen.findByTestId('sign-in-email')).toBeTruthy();
  });
});

it('picks a supported language and formats lengths', async () => {
  expect(pickLocale('pt-BR')).toBe('pt');
  expect(pickLocale('xx')).toBe('en');
  expect(formatLength(125000)).toBe('2:05');
  await act(async () => void (await i18n.changeLanguage('en')));
});
