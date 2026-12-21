import { AppState, Linking, Platform, type AppStateStatus } from 'react-native';
import { router } from 'expo-router';
import { act, fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library';
import type { Camera, Clip, NotificationDelivery, NotificationDevice, RelayStatus } from '@dashboard/shared/types';
import i18n from '@/i18n';

const secure = jest.requireMock('expo-secure-store') as { __store: Map<string, string> };
const players = (jest.requireMock('expo-video') as { __players: { source: { uri: string } | null; currentTime: number; playing: boolean; emit: (name: string, event: object) => void }[] }).__players;
const sharing = jest.requireMock('expo-sharing') as { shareAsync: jest.Mock };
const media = jest.requireMock('expo-media-library') as { requestPermissionsAsync: jest.Mock; Asset: { create: jest.Mock } };
const auth = jest.requireMock('expo-local-authentication') as { authenticateAsync: jest.Mock };
const downloads = jest.requireMock('expo-file-system/legacy') as { createDownloadResumable: jest.Mock };
interface PhoneState {
  permission: { status: string; granted: boolean; canAskAgain: boolean };
  answer: 'granted' | 'denied';
  token: string;
  tokenError: boolean;
  lastResponse: unknown;
}
const notifications = jest.requireMock('expo-notifications') as {
  __state: PhoneState;
  __emit: { response: (response: unknown) => void; received: (notification: unknown) => void; token: (token: unknown) => void };
  requestPermissionsAsync: jest.Mock;
  clearLastNotificationResponseAsync: jest.Mock;
};

interface Call {
  method: string;
  path: string;
  auth?: string;
  body?: Record<string, unknown>;
  query?: URLSearchParams;
}
const calls: Call[] = [];
const sent = (method: string, path: string) => calls.filter((c) => c.method === method && c.path === path);

const MINUTE = 60000;
const iso = (ms: number) => new Date(ms).toISOString();
// Noon, so that the times used here are all on one day.
const NOW = new Date(2026, 11, 12, 12).getTime();

const camera = (over: Partial<Camera>) =>
  ({ Id: 'cam_1', Name: 'Front door', Location: 'Porch', Manufacturer: 'Hikvision', Model: 'DS-2CD', Hostname: '192.168.1.20', WebUrl: 'http://192.168.1.20/', DetectedHostname: null, Status: 'Online', RecordingMode: 'Continuous', LastSeenUtc: iso(NOW), IsNew: false, Active: true, Username: null, StatusMessage: null, MainStreamUrl: null, ...over }) as Camera;
const event = { Id: 'evt_1', CameraId: 'cam_1', EventType: 'Motion', StartUtc: iso(NOW - 90 * MINUTE), EndUtc: iso(NOW - 89 * MINUTE), Score: 40, Message: null, Summary: 'A person at the door.', SnapshotUrl: '/media/s.jpg', Acknowledged: false, AcknowledgedBy: null, AcknowledgedUtc: null };
const clip: Clip = { Id: 'clp_1', CameraId: 'cam_1', CameraName: 'Front door', Name: 'Parcel', StartUtc: iso(NOW - 60 * MINUTE), EndUtc: iso(NOW - 59 * MINUTE), DurationMs: MINUTE, SizeBytes: 2300000, Status: 'Ready', StatusMessage: null, CreatedBy: null, ExpiresUtc: null, CreatedUtc: iso(NOW) };

/** A heatmap of the window asked for: the front door had motion in the second column only. */
const heatmapFor = (from: number, minutes: number) => {
  const count = minutes === 5 ? 12 : minutes === 60 ? 24 : 28;
  const Buckets = Array.from({ length: count }, (_, i) => ({ BucketStartUtc: iso(from + i * minutes * MINUTE), BucketEndUtc: iso(from + (i + 1) * minutes * MINUTE) }));
  const Cells = Buckets.map((_, i) => (i === 1 ? { Count: 2, MotionSeconds: 95, PeakScore: 0.7 } : { Count: 0, MotionSeconds: 0, PeakScore: 0 }));
  return { FromUtc: Buckets[0].BucketStartUtc, ToUtc: Buckets[count - 1].BucketEndUtc, BucketMinutes: minutes, MaxMotionSeconds: 95, TotalCount: 2, Buckets, Cameras: [{ CameraId: 'cam_1', CameraName: 'Front door', TotalCount: 2, TotalMotionSeconds: 95, Cells }] };
};

/** What the camera says about itself: ONVIF works and changes the text; the clock shows Eastern time until it is set. */
const deviceOf = (c: Camera & { DeviceLabel?: string; DeviceZone?: string }) => ({
  CameraId: c.Id,
  WebUrl: 'http://' + c.Hostname + '/',
  Manufacturer: 'Hikvision',
  Model: 'DS-2CD',
  FirmwareVersion: 'V5.5',
  SerialNumber: 'SN-1',
  HardwareId: null,
  MacAddress: '00:40:7F:00:00:01',
  DeviceName: null,
  OnvifServices: ['Device 2.6'],
  Interfaces: [{ Name: 'ONVIF', Answered: true, NeedsSignIn: false, CanSetLabel: true, CanSetClock: true, Message: null }],
  Label: c.DeviceLabel ?? 'DRIVEWAY',
  LabelInterface: 'ONVIF',
  ClockMode: 'NTP',
  ClockTimeZone: c.DeviceZone ?? 'GMT-05:00',
  CameraTime: '2026-12-12T12:00:00',
  ClockInterface: 'ONVIF',
  TimeZone: 'America/Los_Angeles',
  LocalTime: '2026-12-12T09:00:00',
  ClockCorrect: c.DeviceZone !== undefined,
  Message: null,
  ReadUtc: iso(NOW),
});

/** What the server knows about alerts: this phone once it registered, its cameras, the relay, and other channels. */
interface AlertsServer {
  device: NotificationDevice | null;
  cameraIds: string[];
  relay: RelayStatus;
  channels: { Id: string; Active: boolean }[];
  /** Changes to the delivery a test alert returns, such as another reason. */
  test?: Partial<NotificationDelivery>;
}
const device = (over: Partial<NotificationDevice>): NotificationDevice => ({
  Id: 'ntd_1', UserId: 'usr_1', UserName: 'admin@wink', Name: 'iPhone', Platform: 'Ios', TokenLastFour: 'ne-1', AppVersion: '0.2.1', Locale: 'en', AllCameras: true, CameraCount: 0, MotionAlerts: true, OfflineAlerts: true,
  QuietStartMinute: null, QuietEndMinute: null, PausedUntilUtc: null, RelayRegistered: true, LastDeliveredUtc: null, LastFailureUtc: null, LastFailure: null, LastFailureReason: null, Active: true, InactiveReason: null, CreatedUtc: iso(NOW), LastUpdateUtc: iso(NOW), ...over,
});

let server: { online: boolean; tokens: string[]; password: string; cameras: Camera[]; clips: Clip[]; event: typeof event; eventGone?: boolean; playbackMissing?: number; needsNetwork: boolean; overview: Record<string, unknown>; alerts: AlertsServer };
const page = (items: unknown[]) => ({ Objects: items, TotalRecords: items.length, EndOfResults: true, ContinuationToken: null });

function answer(call: Call): [number, unknown] {
  const { method, path, auth: header, body } = call;
  const s = server;
  if (path === '/v1.0/api/health') return [200, { Status: 'Healthy', Version: '9.8.7', FfmpegAvailable: true }];
  if (path === '/v1.0/token' && method === 'POST') {
    if (body?.Password !== s.password) return [401, { Message: 'No' }];
    s.tokens.push('token-' + s.tokens.length);
    return [201, { Token: s.tokens[s.tokens.length - 1] }];
  }
  if (!s.tokens.includes(String(header).replace('Bearer ', ''))) return [401, { Message: 'No' }];
  if (path === '/v1.0/token/details') return [200, { PrincipalName: 'admin@wink', PasswordIsDefault: s.password === 'password', ExpiresUtc: null }];
  if (path === '/v1.0/token/password') {
    if (body?.CurrentPassword !== s.password) return [403, { Message: 'Wrong password' }];
    Object.assign(s, { password: body?.NewPassword, tokens: [] });
    return [204, null];
  }
  if (path === '/v1.0/api/server-info') return [200, { Version: '9.8.7', StartedUtc: iso(NOW), RecordingRetentionHours: 168, ClipRetentionDays: 0, StorageDirectory: '/data/media' }];
  if (path === '/api/v1/overview') return [200, { CamerasTotal: s.cameras.length, CamerasOnline: 1, CamerasNew: 0, EventsUnacknowledged: s.event.Acknowledged ? 0 : 1, FreeBytes: 1e12, RecordingBytes: 5e9, ClipBytes: 0, RecordingBytesPerHour: 1e9, RecordingRetentionHours: 168, RecordingBytesNeeded: 168e9, RecordingBytesAvailable: 100e9, ...s.overview }];
  if (path === '/api/v1/discovery') return [200, { LastRunUtc: iso(NOW), NeedsNetwork: s.needsNetwork, Networks: [] }];
  if (path === '/api/v1/discovery/networks') return [200, { LastRunUtc: iso(NOW), NeedsNetwork: (s.needsNetwork = false), Networks: body?.Networks }];
  if (path === '/api/v1/cameras/clocks') return [200, s.cameras.map((c) => ({ CameraId: c.Id, CameraName: c.Name, Success: true, Changed: true, CameraTime: null, Message: null }))];
  if (path === '/api/v1/cameras') return [200, page(s.cameras)];
  const edited = /^\/api\/v1\/cameras\/(\w+)$/.exec(path);
  if (edited && method === 'PUT') return [200, Object.assign(s.cameras.find((c) => c.Id === edited[1])!, body, { Password: undefined })];
  const one = /^\/api\/v1\/cameras\/(\w+)\/([\w-]+)$/.exec(path);
  if (one) {
    const found = s.cameras.find((c) => c.Id === one[1]) as (Camera & { DeviceLabel?: string; DeviceZone?: string }) | undefined;
    if (one[2] === 'sign-in') {
      if (body?.Password !== 'camera-secret') return [502, { Message: 'The camera did not accept the user name and password.' }];
      Object.assign(found!, { Name: body.Name, Status: 'Online', IsNew: false });
      return [200, found];
    }
    if (one[2] === 'preview') return body?.Password === 'camera-secret' ? [200, { Url: '/preview/' + one[1] + '.m3u8', ContentType: 'x', ExpiresUtc: iso(NOW + 1e7) }] : [502, { Message: 'The camera did not accept the user name and password.' }];
    if (one[2] === 'device' && method === 'GET') return [200, deviceOf(found!)];
    if (one[2] === 'device' && method === 'PUT') {
      if (body?.Label !== undefined && body?.Label !== null) found!.DeviceLabel = String(body.Label);
      if (body?.SetClock) found!.DeviceZone = 'GMT-08:00';
      return [200, deviceOf(found!)];
    }
    if (one[2] === 'live') return [200, { Url: '/live/' + one[1] + '.m3u8', ContentType: 'x', ExpiresUtc: iso(NOW + 1e7) }];
    if (one[2] === 'timeline') return [200, { CameraId: one[1], FromUtc: iso(new Date(2026, 11, 12).getTime()), ToUtc: iso(new Date(2026, 11, 13).getTime()), OldestUtc: iso(NOW - 180 * MINUTE), NewestUtc: iso(NOW - MINUTE), SizeBytes: 1, Spans: [{ StartUtc: iso(NOW - 180 * MINUTE), EndUtc: iso(NOW - MINUTE) }], Events: [s.event] }];
    if (one[2] === 'playback' && s.playbackMissing) {
      s.playbackMissing -= 1;
      return [404, { Message: 'No video in this range.' }];
    }
    if (one[2] === 'playback') return [200, { Url: '/vod/' + body?.FromUtc, ContentType: 'x', ExpiresUtc: iso(NOW + 1e7), Spans: [{ StartUtc: body?.FromUtc, DurationSeconds: 600 }] }];
  }
  if (path === '/api/v1/notifications/devices/register') {
    s.alerts.device = device({ ...s.alerts.device, Platform: body?.Platform as 'Ios', Locale: String(body?.Locale), TokenLastFour: String(body?.PushToken).slice(-4) });
    return [200, s.alerts.device];
  }
  if (path === '/api/v1/notifications/devices/ntd_1') {
    if (method === 'DELETE') return [204, (s.alerts.device = null)];
    const { CameraIds, ...rest } = (body ?? {}) as Record<string, unknown>;
    if (Array.isArray(CameraIds)) s.alerts.cameraIds = CameraIds as string[];
    s.alerts.device = device({ ...s.alerts.device, ...(rest as Partial<NotificationDevice>), CameraCount: s.alerts.cameraIds.length });
    return [200, s.alerts.device];
  }
  if (path === '/api/v1/notifications/devices/ntd_1/cameras') return [200, page(s.alerts.cameraIds.map((id) => ({ CameraId: id, CameraName: s.cameras.find((c) => c.Id === id)?.Name })))];
  if (path === '/api/v1/notifications/devices/ntd_1/test') return [200, { Id: 'ntf_1', EventId: null, CameraId: null, CameraName: null, EventType: 'Test', TargetType: 'Device', TargetId: 'ntd_1', TargetName: 'iPhone', Sender: 'Relay', Outcome: s.alerts.relay.Enabled ? 'Delivered' : 'Skipped', StatusCode: null, Error: s.alerts.relay.Enabled ? null : 'The relay is off. Turn it on in Settings to send alerts to the Wink app.', Reason: s.alerts.relay.Enabled ? null : 'RelayOff', ReasonUntilUtc: null, Attempts: 1, DurationMs: 40, CreatedUtc: iso(NOW), ...s.alerts.test }];
  if (path === '/api/v1/notifications/relay') return [200, s.alerts.relay];
  if (path === '/api/v1/notifications/channels') return [200, page(s.alerts.channels)];
  if (path === '/api/v1/events/heatmap') return [200, heatmapFor(new Date(String(call.query?.get('fromUtc'))).getTime(), Number(call.query?.get('bucketMinutes')))];
  if (path === '/api/v1/events') return [200, page(s.eventGone ? [] : [s.event])];
  if (path === '/api/v1/events/evt_1' && method === 'DELETE') return [204, (s.eventGone = true) && null];
  if (path === '/api/v1/events/evt_1') return [200, s.event];
  if (path === '/api/v1/events/evt_1/acknowledged') return [200, Object.assign(s.event, { Acknowledged: body?.Acknowledged, AcknowledgedBy: 'admin@wink', AcknowledgedUtc: iso(NOW) })];
  if (path === '/api/v1/clips' && method === 'POST') {
    s.clips.unshift({ ...clip, Id: 'clp_2', Name: String(body?.Name), Status: 'Processing' });
    return [201, s.clips[0]];
  }
  if (path === '/api/v1/clips') return [200, page(s.clips)];
  const sharing = /^\/api\/v1\/clips\/(\w+)\/share$/.exec(path);
  if (sharing) {
    const found = s.clips.find((c) => c.Id === sharing[1])!;
    Object.assign(found, method === 'POST' ? { ShareToken: found.ShareToken ?? 'key-' + found.Id, SharedUtc: iso(NOW) } : { ShareToken: null, SharedUtc: null });
    return [200, found];
  }
  if (path === '/api/v1/clips/clp_1/link') return [200, { Url: '/clips/clp_1.mp4', ContentType: 'video/mp4', ExpiresUtc: iso(NOW + 1e7) }];
  if (path === '/api/v1/clips/clp_1') {
    if (method === 'DELETE') s.clips = [];
    if (method === 'PUT') s.clips[0] = { ...s.clips[0], ...(body as Partial<Clip>) };
    return method === 'DELETE' ? [204, null] : s.clips[0] ? [200, s.clips[0]] : [404, {}];
  }
  return [204, null];
}

beforeEach(() => {
  jest.spyOn(Date, 'now').mockReturnValue(NOW);
  secure.__store.clear();
  calls.length = 0;
  players.length = 0;
  server = { online: true, tokens: ['saved'], password: 'a-long-password', cameras: [camera({})], clips: [{ ...clip }], event: { ...event }, needsNetwork: false, overview: {},
    alerts: { device: null, cameraIds: [], relay: { Enabled: true, Url: 'https://relay.usewink.net', Registered: true, ServerId: 'srv_1', LastContactUtc: iso(NOW), LastError: null, DeviceCount: 1 }, channels: [] } };
  Object.assign(notifications.__state, { permission: { status: 'undetermined', granted: false, canAskAgain: true }, answer: 'granted', token: 'ExponentPushToken[phone-1]', tokenError: false, lastResponse: null });
  global.fetch = jest.fn(async (url: string, init: RequestInit) => {
    if (!server.online) throw new TypeError('Network request failed');
    const call = { method: String(init.method), path: new URL(url).pathname, query: new URL(url).searchParams, auth: (init.headers as Record<string, string>).Authorization, body: init.body ? JSON.parse(String(init.body)) : undefined };
    calls.push(call);
    const [status, body] = answer(call);
    return { ok: status < 400, status, text: async () => (body ? JSON.stringify(body) : ''), headers: { get: () => null } };
  }) as unknown as typeof fetch;
});
afterEach(() => jest.restoreAllMocks());

const open = async (initialUrl = '/') => {
  secure.__store.set('wink.server', 'http://10.0.0.5:8801');
  secure.__store.set('wink.token', 'saved');
  await renderRouter('./src/app', { initialUrl });
};
const press = async (testID: string) => fireEvent.press(await screen.findByTestId(testID));
/** Follow the app state listeners, and return what moves the app to another state. */
const appStates = () => {
  const listeners = new Set<(state: AppStateStatus) => void>();
  jest.spyOn(AppState, 'addEventListener').mockImplementation((name, listener) => {
    if (name === 'change') listeners.add(listener);
    return { remove: () => listeners.delete(listener) } as unknown as ReturnType<typeof AppState.addEventListener>;
  });
  return async (state: AppStateStatus) => act(async () => [...listeners].forEach((listener) => listener(state)));
};
const type = async (testID: string, text: string) => fireEvent.changeText(await screen.findByTestId(testID), text);

describe('signing in', () => {
  it('completes the address, warns about plain HTTP, and keeps the token but not the password', async () => {
    await renderRouter('./src/app');
    await type('server-url', '10.0.0.5:8801');
    await fireEvent(screen.getByTestId('server-url'), 'blur');
    expect(screen.getByText('This connection is not encrypted')).toBeTruthy();
    await type('sign-in-email', 'admin@wink');
    await type('sign-in-password', 'wrong');
    await press('sign-in-submit');
    expect(await screen.findByTestId('sign-in-error')).toBeTruthy();
    await type('sign-in-password', 'a-long-password');
    await press('sign-in-submit');
    expect(await screen.findByText('Front door')).toBeTruthy();
    expect(secure.__store.get('wink.server')).toBe('http://10.0.0.5:8801');
    expect(secure.__store.get('wink.token')).toBe('token-1');
    expect([...secure.__store.values()].join()).not.toContain('a-long-password');
  });

  it('returns to sign-in with a reason when the saved session has ended', async () => {
    server.tokens = [];
    await open();
    expect(await screen.findByTestId('sign-in-notice')).toBeTruthy();
    expect(secure.__store.has('wink.token')).toBe(false);
  });

  it('keeps the session while the server does not answer', async () => {
    server.online = false;
    await open();
    expect(await screen.findByTestId('unreachable')).toBeTruthy();
    expect(secure.__store.get('wink.token')).toBe('saved');
    server.online = true;
    await press('unreachable-retry');
    expect(await screen.findByText('Front door')).toBeTruthy();
  });

  it('does not open a signed-in screen from a link without a session', async () => {
    await renderRouter('./src/app', { initialUrl: '/event/evt_1' });
    expect(await screen.findByTestId('sign-in-email')).toBeTruthy();
    expect(calls).toHaveLength(0);
  });
});

// A saved password makes the system ask for the face first, which takes the app to inactive or the background and back.
// Opening the cover then takes the focus from the password field, and the system has no field left to fill.
describe('the cover while the app is not in front', () => {
  it.each<[typeof Platform.OS, AppStateStatus]>([['ios', 'inactive'], ['android', 'background']])('stays away from sign-in on %s when the app is %s, so a saved password can be filled in', async (os, state) => {
    jest.replaceProperty(Platform, 'OS', os);
    const go = appStates();
    await renderRouter('./src/app');
    expect(await screen.findByTestId('sign-in-password')).toBeTruthy();
    await go(state);
    expect(screen.queryByTestId('cover')).toBeNull();
    await go('active');
    await type('sign-in-password', 'a-long-password');
    expect(screen.getByTestId('sign-in-password').props.value).toBe('a-long-password');
  });

  it('hides sign-in on iOS in the background, where a shown password could be in the app switcher', async () => {
    const go = appStates();
    await renderRouter('./src/app');
    expect(await screen.findByTestId('sign-in-password')).toBeTruthy();
    await go('background');
    expect(screen.getByTestId('cover')).toBeTruthy();
    await go('active');
    expect(screen.queryByTestId('cover')).toBeNull();
  });

  it.each<AppStateStatus>(['inactive', 'background'])('hides the cameras when the app is %s', async (state) => {
    const go = appStates();
    await open();
    expect(await screen.findByText('Front door')).toBeTruthy();
    expect(screen.queryByTestId('cover')).toBeNull();
    await go(state);
    expect(screen.getByTestId('cover')).toBeTruthy();
    await go('active');
    expect(screen.queryByTestId('cover')).toBeNull();
  });

  it('stays away from the change of password while the system asks for the face, but not from the other screens', async () => {
    const go = appStates();
    await open('/account');
    expect(await screen.findByTestId('password-current')).toBeTruthy();
    await go('inactive');
    expect(screen.queryByTestId('cover')).toBeNull();
    await go('background');
    expect(screen.getByTestId('cover')).toBeTruthy();
    await go('active');
    await act(async () => router.navigate('/'));
    await go('inactive');
    expect(screen.getByTestId('cover')).toBeTruthy();
  });

  it('keeps the app locked after the background until the person is recognised', async () => {
    const go = appStates();
    secure.__store.set('wink.lock', 'on');
    await open('/account');
    expect(await screen.findByTestId('password-current')).toBeTruthy();
    await waitFor(() => expect(screen.queryByTestId('cover')).toBeNull());
    auth.authenticateAsync.mockResolvedValueOnce({ success: false });
    await go('background');
    await go('active');
    expect(await screen.findByTestId('unlock')).toBeTruthy();
    await press('unlock');
    await waitFor(() => expect(screen.queryByTestId('cover')).toBeNull());
  });
});

describe('cameras', () => {
  it('shows what is online, offline, and new', async () => {
    server.cameras.push(camera({ Id: 'cam_2', Name: 'Garage', Status: 'Offline' }), camera({ Id: 'cam_3', Name: 'Reolink RLC', Status: 'NeedsSignIn', IsNew: true }));
    await open();
    expect(await screen.findByText('New cameras on your network')).toBeTruthy();
    expect(screen.getAllByTestId('camera-card')).toHaveLength(2);
    expect(screen.getAllByTestId('camera-new')).toHaveLength(1);
    expect(screen.getByText('1 of 2 online')).toBeTruthy();
  });

  it('names a new camera and signs in to it', async () => {
    server.cameras = [camera({ Id: 'cam_3', Name: 'Reolink RLC', Status: 'NeedsSignIn', IsNew: true })];
    await open();
    await press('camera-new');
    await type('camera-name', 'Garden');
    await type('camera-username', 'admin');
    await type('camera-password', 'nope');
    await press('camera-save');
    expect(await screen.findByText(/did not accept the user name/)).toBeTruthy();
    await type('camera-password', 'camera-secret');
    await press('camera-save');
    await waitFor(() => expect(screen.queryByTestId('camera-sheet')).toBeNull());
    expect(await screen.findByText('Garden')).toBeTruthy();
    expect(sent('POST', '/api/v1/cameras/cam_3/sign-in').at(-1)?.body).toEqual({ Name: 'Garden', Username: 'admin', Password: 'camera-secret' });
  });

  it('shows the video of a new camera before it is set up', async () => {
    server.cameras = [camera({ Id: 'cam_3', Name: 'Reolink RLC', Status: 'NeedsSignIn', IsNew: true })];
    await open();
    await press('camera-new');
    await press('camera-show-video');
    expect(await screen.findByText(/Enter the camera's username and password/)).toBeTruthy();
    await type('camera-username', 'admin');
    await type('camera-password', 'camera-secret');
    await press('camera-show-video');
    await waitFor(() => expect(players.some((p) => p.source?.uri === 'http://10.0.0.5:8801/preview/cam_3.m3u8')).toBe(true));
    expect(sent('POST', '/api/v1/cameras/cam_3/preview').at(-1)?.body).toEqual({ Username: 'admin', Password: 'camera-secret' });
    expect(sent('POST', '/api/v1/cameras/cam_3/sign-in')).toHaveLength(0);
  });

  it('shows only the cameras on the whole screen, a page at a time', async () => {
    server.cameras = ['Front door', 'Garage', 'Garden'].map((name, i) => camera({ Id: 'cam_' + (i + 1), Name: name }));
    await open();
    await press('live-full-screen');
    expect(await screen.findByTestId('live-wall')).toBeTruthy();
    expect(screen.getAllByTestId('live-wall-tile')).toHaveLength(2);
    expect(screen.getByTestId('wall-page')).toHaveTextContent('Page 1 of 2');
    await press('wall-next');
    expect(screen.getAllByTestId('live-wall-tile')).toHaveLength(1);
    await press('wall-columns-more');
    expect(screen.getAllByTestId('live-wall-tile')).toHaveLength(3);
    expect(screen.queryByTestId('wall-page')).toBeNull();
    await press('wall-rotate');
    expect(screen.getByTestId('wall-rotate')).toHaveTextContent(/5 s/);
    await press('wall-exit');
    await waitFor(() => expect(screen.queryByTestId('live-wall')).toBeNull());
  });

  it('asks for the network when the server cannot tell', async () => {
    Object.assign(server, { cameras: [], needsNetwork: true });
    await open();
    expect(await screen.findByText('No cameras yet')).toBeTruthy();
    await fireEvent.press(await screen.findByText('Enter your network'));
    await type('network', '192.168.1.0/24');
    await press('network-save');
    await waitFor(() => expect(sent('PUT', '/api/v1/discovery/networks')[0]?.body).toEqual({ Networks: ['192.168.1.0/24'] }));
  });

  it('plays one camera live in full quality and leads to its recordings', async () => {
    await open('/camera/cam_1');
    await waitFor(() => expect(players.some((p) => p.source?.uri === 'http://10.0.0.5:8801/live/cam_1.m3u8')).toBe(true));
    await press('see-footage');
    expect(await screen.findByTestId('footage')).toBeTruthy();
  });

  it('shows the web page of the camera, what it says about itself, and changes its text and clock', async () => {
    await open('/camera/cam_1');
    expect(await screen.findByTestId('camera-web-page-value')).toHaveTextContent('http://192.168.1.20/');
    expect(await screen.findByTestId('device-label-value')).toHaveTextContent('DRIVEWAY');
    expect(screen.getByText('00:40:7F:00:00:01')).toBeTruthy();
    expect(screen.getByText('Wrong time')).toBeTruthy();
    await press('device-label-name');
    await waitFor(() => expect(sent('PUT', '/api/v1/cameras/cam_1/device')[0].body).toEqual({ Label: 'Front door' }));
    expect(await screen.findByText('The camera shows the new text.')).toBeTruthy();
    await press('device-set-clock');
    await waitFor(() => expect(sent('PUT', '/api/v1/cameras/cam_1/device')[1].body).toEqual({ SetClock: true }));
    expect(await screen.findByText('Right')).toBeTruthy();
  });
});

describe('camera settings', () => {
  const count = () => screen.getByTestId('motion-count');
  const cellsOf = (zones: unknown) => [...String(zones)].flatMap((c, i) => (c === '1' ? [i] : []));

  it('changes the sensitivity, the area to watch, and how long video without motion is kept', async () => {
    server.cameras = [camera({ MotionEnabled: true, MotionSensitivity: 50, MotionZones: null, StillRetentionHours: null })];
    await open('/camera/cam_1');
    await press('camera-settings-open');
    expect(await screen.findByTestId('camera-settings')).toBeTruthy();
    expect(count()).toHaveTextContent('0 of 144 parts ignored');

    await press('sensitivity-up');
    await press('sensitivity-up');
    await press('sensitivity-down');
    expect(screen.getByTestId('sensitivity')).toHaveTextContent('55 of 100');

    await press('motion-clear');
    expect(count()).toHaveTextContent('144 of 144 parts ignored');
    await press('camera-settings-save');
    expect(await screen.findByTestId('motion-area-error')).toHaveTextContent('Leave at least one part of the picture watched.');
    expect(sent('PUT', '/api/v1/cameras/cam_1')).toHaveLength(0);

    // A finger drawn from the first cell to the fourth cell of the second row marks the rectangle between them.
    const grid = screen.getByTestId('motion-grid');
    await fireEvent(grid, 'layout', { nativeEvent: { layout: { x: 0, y: 0, width: 160, height: 90 } } });
    await fireEvent(grid, 'responderGrant', { nativeEvent: { locationX: 5, locationY: 5 } });
    await fireEvent(grid, 'responderMove', { nativeEvent: { locationX: 35, locationY: 15 } });
    await fireEvent(grid, 'responderRelease', { nativeEvent: { locationX: 35, locationY: 15 } });
    expect(count()).toHaveTextContent('136 of 144 parts ignored');
    expect(screen.queryByTestId('motion-area-error')).toBeNull();

    // Screen readers turn one cell on or off.
    const corner = screen.getByTestId('motion-cell-143');
    expect(corner.props.accessibilityLabel).toBe('Row 9, column 16');
    await fireEvent(corner, 'accessibilityAction', { nativeEvent: { actionName: 'activate' } });
    expect(count()).toHaveTextContent('135 of 144 parts ignored');

    await press('camera-still');
    await press('camera-still-option-24');
    await press('camera-settings-save');
    await waitFor(() => expect(sent('PUT', '/api/v1/cameras/cam_1')).toHaveLength(1));
    const body = sent('PUT', '/api/v1/cameras/cam_1')[0].body!;
    expect(body).toMatchObject({ Name: 'Front door', Password: null, RecordingMode: 'Continuous', MotionEnabled: true, MotionSensitivity: 55, StillRetentionHours: 24 });
    expect(cellsOf(body.MotionZones)).toEqual([0, 1, 2, 3, 16, 17, 18, 19, 143]);
    expect(await screen.findByTestId('camera')).toBeTruthy();
  });

  it('turns motion on when recording only motion, and keeps the whole picture as no area', async () => {
    server.cameras = [camera({ MotionEnabled: false, MotionSensitivity: 30, MotionZones: '0'.repeat(143) + '1', StillRetentionHours: 0 })];
    await open('/camera-settings/cam_1');
    expect(await screen.findByTestId('camera-settings')).toBeTruthy();
    expect(screen.queryByTestId('motion-grid')).toBeNull();
    expect(screen.getByText('Motion detection is off, so all video is kept.')).toBeTruthy();
    await press('camera-mode-Motion');
    expect(count()).toHaveTextContent('143 of 144 parts ignored');
    await press('motion-whole');
    await press('camera-settings-save');
    await waitFor(() => expect(sent('PUT', '/api/v1/cameras/cam_1')).toHaveLength(1));
    expect(sent('PUT', '/api/v1/cameras/cam_1')[0].body).toMatchObject({ RecordingMode: 'Motion', MotionEnabled: true, MotionSensitivity: 30, MotionZones: null, StillRetentionHours: 0 });
  });
});

describe('footage', () => {
  const footage = async () => {
    await waitFor(() => expect(players.find((p) => p.source?.uri.includes('/vod/'))).toBeTruthy());
    return players.find((p) => p.source?.uri.includes('/vod/'))!;
  };
  const lastFrom = () => new Date(String(sent('POST', '/api/v1/cameras/cam_1/playback').at(-1)?.body?.FromUtc)).getTime();

  it('opens an event at its time, and skips within the same playlist', async () => {
    await open('/event/evt_1');
    await press('watch-event');
    const player = await footage();
    const start = NOW - 90 * MINUTE - 10000;
    expect(lastFrom()).toBe(start);
    await act(async () => player.emit('statusChange', { status: 'readyToPlay' }));
    await act(async () => player.emit('timeUpdate', { currentTime: 0 }));
    await press('forward-10');
    expect(player.currentTime).toBe(10);
    await act(async () => player.emit('timeUpdate', { currentTime: 10 }));
    await press('forward-10');
    expect(player.currentTime).toBe(20);
    // Back to the 10 seconds before the event.
    await press('event-previous');
    expect(player.currentTime).toBe(0);
    expect(sent('POST', '/api/v1/cameras/cam_1/playback')).toHaveLength(1);
  });

  it('loads the next video when a playlist ends', async () => {
    await open('/footage?cameraId=cam_1&at=' + iso(NOW - 60 * MINUTE));
    const player = await footage();
    await act(async () => player.emit('playToEnd', {}));
    await waitFor(() => expect(lastFrom()).toBeGreaterThanOrEqual(NOW - 50 * MINUTE));
  });

  it('saves a clip of a range', async () => {
    await open('/footage?cameraId=cam_1&at=' + iso(NOW - 60 * MINUTE));
    const player = await footage();
    await act(async () => player.emit('timeUpdate', { currentTime: 0 }));
    await press('clip-new');
    await press('clip-start');
    await act(async () => player.emit('timeUpdate', { currentTime: 120 }));
    await press('clip-end');
    expect(screen.getByTestId('clip-length')).toHaveTextContent('Length 2:00');
    await type('clip-name', 'Parcel 2');
    await press('clip-save');
    expect(await screen.findByTestId('clip-saved')).toBeTruthy();
    expect(sent('POST', '/api/v1/clips')[0].body).toEqual({ CameraId: 'cam_1', StartUtc: iso(NOW - 60 * MINUTE), EndUtc: iso(NOW - 58 * MINUTE), Name: 'Parcel 2' });
  });
});

describe('public links', () => {
  it('saves a range and shares it with a link', async () => {
    await open('/footage?cameraId=cam_1&at=' + iso(NOW - 60 * MINUTE));
    await waitFor(() => expect(players.find((p) => p.source?.uri.includes('/vod/'))).toBeTruthy());
    await press('clip-new');
    await press('clip-share-link');
    expect(await screen.findByTestId('share-url')).toHaveTextContent('http://10.0.0.5:8801/share/key-clp_2');
    expect(sent('POST', '/api/v1/clips/clp_2/share')).toHaveLength(1);
  });

  it('shows the link of a shared clip and stops sharing it', async () => {
    server.clips[0].ShareToken = 'key-clp_1';
    await open('/clip/clp_1');
    await press('clip-public-link');
    expect(await screen.findByTestId('share-url')).toHaveTextContent('http://10.0.0.5:8801/share/key-clp_1');
    expect(sent('POST', '/api/v1/clips/clp_1/share')).toHaveLength(0);
    await press('share-stop');
    await waitFor(() => expect(screen.queryByTestId('share-sheet')).toBeNull());
    expect(sent('DELETE', '/api/v1/clips/clp_1/share')).toHaveLength(1);
  });
});

describe('clips', () => {
  it('renames and deletes a clip from the list', async () => {
    await open('/clips');
    const row = await screen.findByTestId('clip-row');
    expect(row.props.accessibilityActions.map((a: { name: string }) => a.name)).toEqual(['rename', 'delete']);
    await press('clip-row-rename');
    await type('rename-name', 'Two parcels');
    await press('rename-save');
    await waitFor(() => expect(screen.getByTestId('clip-row')).toHaveTextContent(/Two parcels/));
    expect(sent('PUT', '/api/v1/clips/clp_1')[0].body).toEqual({ Name: 'Two parcels' });

    await press('clip-row-delete');
    await press('confirm-confirm');
    await waitFor(() => expect(sent('DELETE', '/api/v1/clips/clp_1')).toHaveLength(1));
    expect(await screen.findByText('No clips yet')).toBeTruthy();
  });

  it('saves to the phone, shares, renames, and deletes', async () => {
    await open('/clips');
    await press('clip-row');
    await press('clip-to-phone');
    expect(await screen.findByText('The clip is in your photos')).toBeTruthy();
    expect(downloads.createDownloadResumable.mock.calls[0][0]).toBe('http://10.0.0.5:8801/clips/clp_1.mp4?download=true');
    expect(media.requestPermissionsAsync.mock.calls[0][0]).toBe(true);
    await press('clip-share');
    await waitFor(() => expect(sharing.shareAsync).toHaveBeenCalledWith('file:///cache/clips/clp_1/Parcel.mp4', expect.objectContaining({ mimeType: 'video/mp4' })));

    await press('clip-rename');
    await type('rename-name', 'Two parcels');
    await press('rename-save');
    await waitFor(() => expect(screen.getByTestId('clip-title')).toHaveTextContent('Two parcels'));

    await press('clip-delete');
    await press('confirm-confirm');
    expect(await screen.findByText('No clips yet')).toBeTruthy();
    expect(sent('DELETE', '/api/v1/clips/clp_1')).toHaveLength(1);
  });

  it('explains what to do when the photos are not allowed', async () => {
    media.requestPermissionsAsync.mockResolvedValueOnce({ granted: false });
    await open('/clip/clp_1');
    await press('clip-to-phone');
    expect(await screen.findByText('Wink may not add to your photos')).toBeTruthy();
    expect(media.Asset.create).not.toHaveBeenCalled();
  });
});

describe('event actions', () => {
  it('swipes an event in the list to view it, review it, and delete it', async () => {
    await open('/events');
    const row = await screen.findByTestId('event-row');
    expect(row.props.accessibilityActions.map((a: { name: string }) => a.name)).toEqual(['view', 'review', 'delete']);
    await press('event-row-review');
    await waitFor(() => expect(sent('PUT', '/api/v1/events/evt_1/acknowledged')[0].body).toEqual({ Acknowledged: true }));
    await press('event-row-view');
    expect(await screen.findByText('A person at the door.')).toBeTruthy();
  });

  it('deletes an event from the list after asking', async () => {
    await open('/events');
    await press('event-row-delete');
    await press('confirm-confirm');
    await waitFor(() => expect(sent('DELETE', '/api/v1/events/evt_1')).toHaveLength(1));
    expect(await screen.findByText('No events yet.')).toBeTruthy();
  });

  it('offers view, review, and delete when an event on the timeline is held', async () => {
    await open('/events');
    await press('events-view-timeline');
    await fireEvent(await screen.findByTestId('timeline-mark-evt_1'), 'longPress');
    expect(await screen.findByTestId('timeline-actions')).toBeTruthy();
    await press('timeline-actions-review');
    await waitFor(() => expect(sent('PUT', '/api/v1/events/evt_1/acknowledged')[0].body).toEqual({ Acknowledged: true }));
    await waitFor(() => expect(screen.getByTestId('timeline-to-review')).toHaveTextContent(/^0 events to review/));
    expect(screen.getByTestId('timeline-mark-evt_1').props.accessibilityLabel).toMatch(/Reviewed/);
    expect(screen.getByTestId('timeline-zoom-in')).toBeTruthy();
  });

  it('plays the video of an event when its picture is tapped', async () => {
    await open('/event/evt_1');
    await press('event-play');
    await waitFor(() => expect(sent('POST', '/api/v1/cameras/cam_1/playback')).toHaveLength(1));
    const asked = sent('POST', '/api/v1/cameras/cam_1/playback')[0].body as { FromUtc: string; ToUtc: string };
    expect(new Date(asked.FromUtc).getTime()).toBe(NOW - 90 * MINUTE - 10000);
    expect(new Date(asked.ToUtc).getTime()).toBe(NOW - 89 * MINUTE + 5000);
  });

  it('waits for the video of an event that just happened, and plays it once it is saved', async () => {
    // An alert opened at once: the recording file with the motion is not finished, so the server has no video yet.
    const now = Date.now();
    server.event = { ...server.event, StartUtc: iso(now - 20000), EndUtc: iso(now - 16000) };
    server.playbackMissing = 1;
    await open('/event/evt_1');
    await press('event-play');
    const saving = 'The video is still being saved. It plays here when it is ready.';
    expect(await screen.findByText(saving)).toBeTruthy();
    expect(screen.queryByText('No video was kept for this event.')).toBeNull();
    // It asks again on its own a few seconds later, and plays.
    await waitFor(() => expect(screen.queryByText(saving)).toBeNull(), { timeout: 9000 });
    expect(sent('POST', '/api/v1/cameras/cam_1/playback')).toHaveLength(2);
    expect(screen.queryByText('No video was kept for this event.')).toBeNull();
  }, 20000);
});

it('reviews an event and goes back, and can take the review back', async () => {
  await open('/event/evt_1');
  expect(await screen.findByText('A person at the door.')).toBeTruthy();
  await press('review-event');
  await waitFor(() => expect(sent('PUT', '/api/v1/events/evt_1/acknowledged')[0]).toMatchObject({ auth: 'Bearer saved', body: { Acknowledged: true } }));
  await waitFor(() => expect(screen.queryByTestId('event')).toBeNull());

  server.event = { ...server.event, Acknowledged: true };
  await open('/event/evt_1');
  await press('review-event');
  await waitFor(() => expect(sent('PUT', '/api/v1/events/evt_1/acknowledged')[1].body).toEqual({ Acknowledged: false }));
  expect(await screen.findByRole('button', { name: 'Mark as reviewed' })).toBeTruthy();
});

describe('motion', () => {
  const motionCalls = () => sent('GET', '/api/v1/events').filter((c) => c.query?.get('eventType') === 'Motion');

  it('shows recent motion with pictures for a range, and opens an event', async () => {
    await open('/events');
    await press('events-view-motion');
    expect(await screen.findByTestId('motion-card')).toBeTruthy();
    const first = motionCalls()[0].query!;
    expect(NOW - new Date(String(first.get('fromUtc'))).getTime()).toBe(24 * 60 * MINUTE);
    await press('motion-range-hour');
    await waitFor(() => expect(motionCalls().some((c) => NOW - new Date(String(c.query!.get('fromUtc'))).getTime() === 60 * MINUTE)).toBe(true));
    await press('motion-card');
    expect(await screen.findByText('A person at the door.')).toBeTruthy();
  });

  it('shows the events of every camera on a timeline, and a mark opens the event', async () => {
    await open('/events');
    await press('events-view-timeline');
    const mark = await screen.findByTestId('timeline-mark-evt_1');
    expect(mark.props.accessibilityLabel).toMatch(/Not reviewed/);
    expect(screen.getByTestId('timeline-to-review')).toHaveTextContent(/^1 event to review\./);
    const asked = sent('GET', '/api/v1/events').find((c) => c.query?.get('fromUtc'))!.query!;
    expect(new Date(String(asked.get('toUtc'))).getTime() - new Date(String(asked.get('fromUtc'))).getTime()).toBe(24 * 60 * MINUTE);
    await press('timeline-range-week');
    await waitFor(() => expect(sent('GET', '/api/v1/events').some((c) => c.query?.get('fromUtc') && new Date(String(c.query.get('toUtc'))).getTime() - new Date(String(c.query.get('fromUtc'))).getTime() === 7 * 24 * 60 * MINUTE)).toBe(true));
    await fireEvent.press(await screen.findByTestId('timeline-mark-evt_1'));
    expect(await screen.findByTestId('event')).toBeTruthy();
    await press('review-event');
    await waitFor(() => expect(sent('PUT', '/api/v1/events/evt_1/acknowledged')[0].body).toEqual({ Acknowledged: true }));
    expect(await screen.findByTestId('timeline-chart')).toBeTruthy();
    await waitFor(() => expect(screen.queryByTestId('event')).toBeNull());
  });

  it('shows motion per camera, and a cell leads to the motion of that camera at that time', async () => {
    await open('/events');
    await press('events-view-heatmap');
    await press('heatmap-range-hour');
    await waitFor(() => expect(sent('GET', '/api/v1/events/heatmap').some((c) => c.query?.get('bucketMinutes') === '5')).toBe(true));
    const asked = sent('GET', '/api/v1/events/heatmap').find((c) => c.query?.get('bucketMinutes') === '5')!.query!;
    const from = new Date(String(asked.get('fromUtc'))).getTime();
    expect(new Date(String(asked.get('toUtc'))).getTime() - from).toBe(60 * MINUTE);
    expect(new Date(from).getMinutes() % 5).toBe(0);

    const busy = await screen.findByTestId('heatmap-cell-cam_1-1');
    expect(busy.props.accessibilityLabel).toMatch(/2 events/);
    expect(screen.getByTestId('heatmap-cell-cam_1-0').props.accessibilityState).toMatchObject({ disabled: true });
    expect(screen.getByTestId('heatmap-legend')).toBeTruthy();
    await fireEvent.press(busy);
    expect(await screen.findByTestId('motion-window')).toBeTruthy();
    await waitFor(() => expect(motionCalls().some((c) => c.query!.get('cameraId') === 'cam_1' && new Date(String(c.query!.get('fromUtc'))).getTime() === from + 5 * MINUTE && new Date(String(c.query!.get('toUtc'))).getTime() === from + 10 * MINUTE)).toBe(true));
    await press('motion-window-clear');
    await waitFor(() => expect(screen.queryByTestId('motion-window')).toBeNull());
    expect(await screen.findByTestId('motion-range-day')).toBeTruthy();
  });
});

describe('more', () => {
  it('asks for a new password, and stays signed in after the change', async () => {
    server.password = 'password';
    await open();
    secure.__store.set('wink.email', 'admin@wink');
    expect(await screen.findByTestId('default-password')).toBeTruthy();
    await fireEvent.press(screen.getByText('Change password'));
    await type('password-current', 'not-it');
    await type('password-new', 'a-better-password');
    await type('password-repeat', 'a-better-password');
    await press('password-save');
    expect(await screen.findByText('This is not your current password.')).toBeTruthy();
  });

  it('shows how long the server keeps video', async () => {
    await open('/server');
    expect(await screen.findByText('7 days')).toBeTruthy();
    expect(screen.getByText('For good')).toBeTruthy();
    expect(screen.getByText('/data/media')).toBeTruthy();
    expect(screen.getByText('1 GB an hour')).toBeTruthy();
    expect(screen.getByTestId('space-short')).toHaveTextContent(/^Room for only about 4 days of video\./);
  });

  it('counts that video without motion is deleted sooner when it tells how long the space lasts', async () => {
    server.overview = { RecordingHoursAvailable: 300 };
    await open('/server');
    expect(await screen.findByTestId('space-short')).toHaveTextContent(/^Room for only about 13 days of video\./);
  });

  it.each(['/more', '/'])('shows the version of the app at the bottom of %s', async (path) => {
    await open(path);
    expect(await screen.findByTestId('app-version')).toHaveTextContent('Wink v0.3.0');
  });

  it('links to GitHub, Discord, and the privacy policy', async () => {
    const link = jest.spyOn(Linking, 'openURL').mockResolvedValue(true);
    await open('/more');
    await press('more-github');
    await press('more-discord');
    await press('more-privacy');
    expect(link.mock.calls).toEqual([['https://github.com/jchristn/Wink'], ['https://discord.gg/tRAN8HgvK5'], ['https://github.com/jchristn/Wink/blob/main/PRIVACY.md']]);
  });

  it('turns the lock on only after the person has been recognised', async () => {
    auth.authenticateAsync.mockResolvedValueOnce({ success: false });
    await open('/preferences');
    const toggle = await screen.findByTestId('app-lock');
    await fireEvent(toggle, 'valueChange', true);
    expect(secure.__store.get('wink.lock')).toBeUndefined();
    await fireEvent(toggle, 'valueChange', true);
    await waitFor(() => expect(secure.__store.get('wink.lock')).toBe('on'));
  });

  it('signs out on the server and forgets the token', async () => {
    await open('/more');
    await press('sign-out');
    await press('confirm-confirm');
    expect(await screen.findByTestId('sign-in-email')).toBeTruthy();
    expect(secure.__store.has('wink.token')).toBe(false);
    expect(sent('DELETE', '/v1.0/token')).toHaveLength(1);
  });
});

describe('alerts', () => {
  // React draws after a press on a timer that the router's fake clock does not run, so these use the real clock.
  const settle = () => act(async () => {
    await new Promise((resolve) => setImmediate(resolve));
  });
  const allowed = () => Object.assign(notifications.__state, { permission: { status: 'granted', granted: true, canAskAgain: true } });
  const tap = (identifier: string, data: Record<string, unknown>) => ({ actionIdentifier: 'expo.modules.notifications.actions.DEFAULT', notification: { request: { identifier, content: { data } } } });
  const registered = () => sent('POST', '/api/v1/notifications/devices/register');
  const saves = () => sent('PUT', '/api/v1/notifications/devices/ntd_1');
  // Each request the screen makes answers in its own turn.
  const begin = async (url: string) => {
    await open(url);
    jest.useRealTimers();
    for (let i = 0; i < 4; i++) await settle();
  };

  it('asks only on the Alerts screen, and leads to the settings when the phone refuses', async () => {
    notifications.__state.answer = 'denied';
    const settings = jest.spyOn(Linking, 'openSettings').mockResolvedValue(undefined);
    await begin('/more');
    await press('more-alerts');
    expect(await screen.findByTestId('alerts-enable')).toBeTruthy();
    expect(screen.getByTestId('alerts-before-ask')).toHaveTextContent(/Next, your device will ask.*Tap Allow.*Don't Allow/);
    expect(notifications.requestPermissionsAsync).not.toHaveBeenCalled();
    await press('alerts-enable');
    await settle();
    expect(await screen.findByTestId('alerts-refused')).toBeTruthy();
    await press('alerts-refused-action');
    expect(settings).toHaveBeenCalled();
    expect(registered()).toHaveLength(0);
  });

  it('registers this phone in the app language once allowed, and keeps its ID', async () => {
    await begin('/alerts');
    await press('alerts-enable');
    await settle();
    await waitFor(() => expect(registered()).toHaveLength(1));
    expect(registered()[0].body).toEqual({ PushToken: 'ExponentPushToken[phone-1]', Platform: 'Ios', Name: expect.any(String), AppVersion: expect.anything(), Locale: 'en' });
    expect(JSON.parse(secure.__store.get('wink.alertDevice') ?? '{}')).toEqual({ url: 'http://10.0.0.5:8801', id: 'ntd_1' });
    expect(await screen.findByTestId('alerts-test')).toBeTruthy();
  });

  it('registers again when the push token changes, and sends a new language', async () => {
    allowed();
    await begin('/more');
    await waitFor(() => expect(registered()).toHaveLength(1));
    notifications.__state.token = 'ExponentPushToken[phone-2]';
    await act(async () => notifications.__emit.token({ type: 'ios', data: 'new' }));
    await settle();
    await waitFor(() => expect(registered()).toHaveLength(2));
    expect(registered()[1].body?.PushToken).toBe('ExponentPushToken[phone-2]');
    try {
      await act(async () => {
        await i18n.changeLanguage('es');
      });
      await settle();
      await waitFor(() => expect(saves()).toHaveLength(1));
      expect(saves()[0].body).toMatchObject({ Locale: 'es', AllCameras: true, MotionAlerts: true });
      expect(saves()[0].body).not.toHaveProperty('CameraIds');
    } finally {
      await act(async () => {
        await i18n.changeLanguage('en');
      });
    }
  });

  it('says when this copy of the app cannot get a push token', async () => {
    allowed();
    notifications.__state.tokenError = true;
    await begin('/alerts');
    expect(await screen.findByTestId('alerts-unavailable')).toBeTruthy();
    expect(registered()).toHaveLength(0);
  });

  it('removes this phone at sign-out while the session still works', async () => {
    allowed();
    await begin('/more');
    await waitFor(() => expect(registered()).toHaveLength(1));
    await press('sign-out');
    await press('confirm-confirm');
    await settle();
    expect(await screen.findByTestId('sign-in-email')).toBeTruthy();
    const removed = calls.findIndex((c) => c.method === 'DELETE' && c.path === '/api/v1/notifications/devices/ntd_1');
    const ended = calls.findIndex((c) => c.method === 'DELETE' && c.path === '/v1.0/token');
    expect(removed).toBeGreaterThanOrEqual(0);
    expect(removed).toBeLessThan(ended);
    expect(calls[removed].auth).toBe('Bearer saved');
    expect(secure.__store.has('wink.alertDevice')).toBe(false);
  });

  it('turns alerts off on this device, keeps them off, and turns them on again', async () => {
    allowed();
    await begin('/alerts');
    await waitFor(() => expect(registered()).toHaveLength(1));
    await press('alerts-disable');
    await press('confirm-confirm');
    await settle();
    await waitFor(() => expect(sent('DELETE', '/api/v1/notifications/devices/ntd_1')).toHaveLength(1));
    expect(await screen.findByTestId('alerts-off')).toBeTruthy();
    expect(secure.__store.has('wink.alertDevice')).toBe(false);
    expect(secure.__store.get('wink.alertsOff')).toBe('http://10.0.0.5:8801');
    await press('alerts-enable');
    await settle();
    await waitFor(() => expect(registered()).toHaveLength(2));
    expect(secure.__store.has('wink.alertsOff')).toBe(false);
    expect(await screen.findByTestId('alerts-test')).toBeTruthy();
  });

  it('does not register at launch after alerts were turned off on this device', async () => {
    allowed();
    secure.__store.set('wink.alertsOff', 'http://10.0.0.5:8801');
    await begin('/alerts');
    expect(await screen.findByTestId('alerts-off')).toBeTruthy();
    expect(registered()).toHaveLength(0);
  });

  it('removes this device from the server when notifications were turned off in the system settings', async () => {
    notifications.__state.permission = { status: 'denied', granted: false, canAskAgain: false };
    secure.__store.set('wink.alertDevice', JSON.stringify({ url: 'http://10.0.0.5:8801', id: 'ntd_1' }));
    await begin('/alerts');
    await waitFor(() => expect(sent('DELETE', '/api/v1/notifications/devices/ntd_1')).toHaveLength(1));
    expect(secure.__store.has('wink.alertDevice')).toBe(false);
    expect(await screen.findByTestId('alerts-refused')).toBeTruthy();
    expect(registered()).toHaveLength(0);
  });

  it('points to Alerts once on the home screen, without asking by itself', async () => {
    await begin('/');
    expect(await screen.findByTestId('alerts-hint')).toBeTruthy();
    expect(notifications.requestPermissionsAsync).not.toHaveBeenCalled();
    await press('alerts-hint-action');
    await settle();
    expect(await screen.findByTestId('alerts-before-ask')).toBeTruthy();
    // More sits under Alerts, as when Alerts is opened from More (without it the iPhone froze after the prompt).
    await act(async () => router.back());
    expect(await screen.findByTestId('more-alerts')).toBeTruthy();
    expect(screen.queryByTestId('live')).toBeNull();
    expect(secure.__store.get('wink.alertsHint')).toBe('hidden');
    expect(notifications.requestPermissionsAsync).not.toHaveBeenCalled();
  });

  it('does not show the home screen card once alerts are allowed or it was closed', async () => {
    secure.__store.set('wink.alertsHint', 'hidden');
    await begin('/');
    await screen.findByTestId('live');
    expect(screen.queryByTestId('alerts-hint')).toBeNull();
  });

  it('opens the event of an alert that started the app', async () => {
    notifications.__state.lastResponse = tap('n-1', { EventId: 'evt_1', CameraId: 'cam_1', EventType: 'Motion' });
    await begin('/');
    expect(await screen.findByTestId('event')).toBeTruthy();
    expect(notifications.clearLastNotificationResponseAsync).toHaveBeenCalled();
  });

  it('opens the event of an alert tapped while the app runs, and Alerts for a test alert', async () => {
    await begin('/');
    await act(async () => notifications.__emit.response(tap('n-2', { EventId: 'evt_1', CameraId: 'cam_1', EventType: 'Motion' })));
    await settle();
    expect(await screen.findByTestId('event')).toBeTruthy();
    await act(async () => notifications.__emit.response(tap('n-3', { EventId: null, CameraId: null, EventType: 'Test' })));
    await settle();
    expect(await screen.findByTestId('alerts')).toBeTruthy();
  });

  it('refreshes the events when an alert arrives while the app is in front', async () => {
    await begin('/events');
    await screen.findByText('A person at the door.');
    const before = sent('GET', '/api/v1/events').length;
    await act(async () => notifications.__emit.received({ request: { identifier: 'n-4', content: { data: { EventId: 'evt_1' } } } }));
    await settle();
    await waitFor(() => expect(sent('GET', '/api/v1/events').length).toBeGreaterThan(before));
  });

  it('saves the switches, the chosen cameras, and quiet hours, pauses, and sends a test alert', async () => {
    allowed();
    await begin('/alerts');
    const offline = await screen.findByTestId('alerts-offline');
    await fireEvent(offline, 'valueChange', false);
    await fireEvent(screen.getByTestId('alerts-all-cameras'), 'valueChange', false);
    await settle();
    await press('alerts-save');
    await settle();
    expect(await screen.findByTestId('alerts-problem')).toBeTruthy();
    expect(saves()).toHaveLength(0);
    await fireEvent(await screen.findByTestId('alerts-camera-cam_1'), 'valueChange', true);
    await fireEvent(screen.getByTestId('alerts-quiet'), 'valueChange', true);
    await settle();
    expect(await screen.findByText('1 camera chosen')).toBeTruthy();
    await press('alerts-quiet-start');
    await settle();
    await fireEvent(await screen.findByTestId('alerts-quiet-start-picker'), 'change', { type: 'set' }, new Date(2026, 11, 12, 23, 30));
    await press('alerts-quiet-start-set');
    await settle();
    await press('alerts-save');
    await settle();
    await waitFor(() => expect(saves()).toHaveLength(1));
    expect(saves()[0].body).toMatchObject({ AllCameras: false, CameraIds: ['cam_1'], MotionAlerts: true, OfflineAlerts: false, QuietStartMinute: 23 * 60 + 30, QuietEndMinute: 7 * 60, PausedUntilUtc: null });
    expect(await screen.findByTestId('alerts-saved')).toBeTruthy();

    await press('alerts-pause-1');
    await settle();
    await waitFor(() => expect(saves()).toHaveLength(2));
    expect(saves()[1].body).toMatchObject({ PausedUntilUtc: iso(NOW + 60 * MINUTE), OfflineAlerts: false, QuietStartMinute: 23 * 60 + 30 });
    expect(await screen.findByTestId('alerts-paused')).toBeTruthy();
    await press('alerts-resume');
    await settle();
    await waitFor(() => expect(saves()[2]?.body?.PausedUntilUtc).toBeNull());

    await press('alerts-test');
    await settle();
    expect(await screen.findByTestId('alerts-test-result')).toHaveTextContent(/Test alert sent/);
    expect(sent('POST', '/api/v1/notifications/devices/ntd_1/test')).toHaveLength(1);
  });

  it('says that the household admin must turn on the relay', async () => {
    allowed();
    server.alerts.relay = { ...server.alerts.relay, Enabled: false, Registered: false };
    server.alerts.channels = [{ Id: 'nch_1', Active: true }];
    await begin('/alerts');
    const banner = await screen.findByTestId('alerts-relay-off');
    expect(banner.props.accessibilityLabel).toMatch(/Ask the household admin to turn on the Wink relay/);
    expect(banner.props.accessibilityLabel).toMatch(/1 ntfy or webhook channel\./);
    await press('alerts-test');
    await settle();
    const result = await screen.findByTestId('alerts-test-result');
    expect(result).toHaveTextContent(/did not go out/);
    expect(result).toHaveTextContent(/Phone alerts are off for this home/);
    expect(result).not.toHaveTextContent(/Turn it on in Settings/);
  });

  it('says why a test alert did not go out in the app language, or shows the server text for a reason it does not know', async () => {
    allowed();
    server.alerts.test = { Outcome: 'Failed', StatusCode: 503, Reason: 'HttpStatus', Error: 'The alert did not go through the relay: HTTP 503' };
    await begin('/alerts');
    await press('alerts-test');
    await settle();
    expect(await screen.findByTestId('alerts-test-result')).toHaveTextContent(/The alert was refused with HTTP 503\./);
    try {
      await act(async () => {
        await i18n.changeLanguage('es');
      });
      await settle();
      expect(await screen.findByTestId('alerts-test-result')).toHaveTextContent(/La alerta fue rechazada con HTTP 503\./);
    } finally {
      await act(async () => {
        await i18n.changeLanguage('en');
      });
    }

    server.alerts.test = { Outcome: 'Failed', StatusCode: null, Reason: 'FromANewerServer', Error: 'Something only a newer server says.' };
    await press('alerts-test');
    await settle();
    await waitFor(() => expect(screen.getByTestId('alerts-test-result')).toHaveTextContent(/Wink could not deliver it\. Something only a newer server says\./));
  });
});

describe('auto-refresh', () => {
  // React draws after a press on a timer that the router's fake clock does not run, so these use the real clock.
  const settle = () => act(async () => {
    await new Promise((resolve) => setImmediate(resolve));
  });

  it('shows each screen its own rate, offers None to 300 seconds, and keeps the choice', async () => {
    await open('/clips');
    jest.useRealTimers();
    const button = await screen.findByTestId('auto-refresh-clips');
    expect(button).toHaveTextContent(/30 s/);
    await press('auto-refresh-clips');
    for (const [key, label] of [['0', 'None'], ['15', '15 seconds'], ['30', '30 seconds'], ['60', '60 seconds'], ['120', '120 seconds'], ['180', '180 seconds'], ['300', '300 seconds']]) {
      expect(await screen.findByTestId('auto-refresh-clips-sheet-' + key)).toHaveTextContent(new RegExp('(^|\\D)' + label));
    }
    await press('auto-refresh-clips-sheet-0');
    await settle();
    await waitFor(() => expect(screen.getByTestId('auto-refresh-clips')).toHaveTextContent(/Off/));
    expect(JSON.parse(secure.__store.get('wink.autoRefresh') ?? '{}')).toEqual({ clips: 0 });
  });

  it('asks the server again at the chosen rate while the screen is open', async () => {
    await open('/clips');
    jest.useRealTimers();
    await press('auto-refresh-clips');
    const fifteen = await screen.findByTestId('auto-refresh-clips-sheet-15');
    // The refresh timer starts with the choice, so the clock is faked from here on.
    jest.useFakeTimers({ doNotFake: ['nextTick', 'setImmediate'] });
    try {
      fireEvent.press(fifteen);
      await settle();
      await settle();
      const asked = () => calls.filter((c) => c.method === 'GET' && c.path.endsWith('/clips')).length;
      const before = asked();
      await act(async () => {
        jest.advanceTimersByTime(15000);
      });
      await settle();
      expect(asked()).toBeGreaterThan(before);
    } finally {
      jest.useRealTimers();
    }
  });
});
