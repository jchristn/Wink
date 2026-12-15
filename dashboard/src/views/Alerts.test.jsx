import { afterEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { makeAuth, renderWithProviders } from '../test/render';
import { ApiError } from '../shared/client';
import { setActiveLocale } from '../i18n';
import { TRANSLATIONS } from '../i18n/resources';
import AlertPhonesView from './AlertPhonesView';
import AlertChannelsView from './AlertChannelsView';
import AlertHistoryView from './AlertHistoryView';
import SettingsView from './SettingsView';
import RelayPanel from '../components/RelayPanel';
import { formatDateTime } from '../i18n/formatters';

const CAMERAS = [
  { Id: 'cam_1', Name: 'Driveway' },
  { Id: 'cam_2', Name: 'Porch' },
  { Id: 'cam_3', Name: 'Garden' }
];
const BASE = { UserId: 'usr_1', UserName: 'pat@home', Platform: 'Ios', TokenLastFour: 'ab12', AppVersion: '1.0.0', Locale: 'en', AllCameras: true, CameraCount: 0, MotionAlerts: true, OfflineAlerts: true, QuietStartMinute: null, QuietEndMinute: null, PausedUntilUtc: null, RelayRegistered: true, LastDeliveredUtc: null, LastFailureUtc: null, LastFailure: null, Active: true, InactiveReason: null, CreatedUtc: '2026-12-01T00:00:00Z', LastUpdateUtc: '2026-12-01T00:00:00Z' };
const PHONES = [
  { ...BASE, Id: 'ntd_1', Name: 'Pat iPhone', AllCameras: false, CameraCount: 2, QuietStartMinute: 22 * 60, QuietEndMinute: 7 * 60 },
  { ...BASE, Id: 'ntd_2', Name: 'Kitchen tablet', Platform: 'Android', PausedUntilUtc: '2999-01-01T08:00:00Z' },
  { ...BASE, Id: 'ntd_3', Name: 'Old phone', LastFailureUtc: '2026-12-14T02:00:00Z', LastFailure: 'Expo said DeviceNotRegistered' },
  { ...BASE, Id: 'ntd_4', Name: 'Lost phone', Active: false, InactiveReason: 'TokenExpired' }
];
const CHANNEL = { Id: 'nch_1', Name: 'Hooks', Type: 'Webhook', Url: 'https://hooks.example.net/wink', Topic: null, SecretSet: true, SecretLastFour: 'f00d', AllCameras: true, CameraCount: 0, MotionAlerts: true, OfflineAlerts: false, AttachSnapshot: false, Active: true, LastDeliveredUtc: null, LastFailureUtc: null, LastFailure: null, CreatedUtc: '2026-12-01T00:00:00Z', LastUpdateUtc: '2026-12-01T00:00:00Z' };
const DELIVERIES = [
  { Id: 'ntf_1', EventId: 'evt_1', CameraId: 'cam_1', CameraName: 'Driveway', EventType: 'CameraOffline', TargetType: 'Device', TargetId: 'ntd_1', TargetName: 'Pat iPhone', Sender: 'Relay', Outcome: 'Delivered', StatusCode: 200, Error: null, Reason: null, ReasonUntilUtc: null, Attempts: 1, DurationMs: 240, CreatedUtc: '2026-12-14T02:14:07Z' },
  { Id: 'ntf_2', EventId: null, CameraId: null, CameraName: null, EventType: 'Test', TargetType: 'Channel', TargetId: 'nch_1', TargetName: 'Hooks', Sender: 'Webhook', Outcome: 'Failed', StatusCode: 500, Error: 'HTTP 500: Server error', Reason: 'HttpStatus', ReasonUntilUtc: null, Attempts: 3, DurationMs: 1200, CreatedUtc: '2026-12-14T02:10:00Z' }
];
const RELAY = { Enabled: false, Url: 'https://relay.usewink.net', Registered: false, ServerId: null, LastContactUtc: null, LastError: null, DeviceCount: 0 };
const READY = { ...RELAY, Enabled: true, Registered: true, ServerId: 'srv_1', DeviceCount: 4 };

const page = (items) => ({ items, totalCount: items.length });
const lists = { 'notifications/devices': PHONES, 'notifications/channels': [CHANNEL], 'notifications/deliveries': DELIVERIES };
const client = (more = {}) => ({
  list: vi.fn(async (collection) => page(lists[collection] || [])),
  listCameras: vi.fn(async () => page(CAMERAS)),
  listNotificationDeviceCameras: vi.fn(async () => page([{ CameraId: 'cam_1', CameraName: 'Driveway' }, { CameraId: 'cam_2', CameraName: 'Porch' }])),
  listNotificationChannelCameras: vi.fn(async () => page([])),
  updateNotificationDevice: vi.fn(async (id, body) => ({ ...PHONES[0], ...body })),
  removeNotificationDevice: vi.fn(async () => undefined),
  testNotificationDevice: vi.fn(async () => ({ ...DELIVERIES[0], Outcome: 'Delivered' })),
  createNotificationChannel: vi.fn(async (body) => ({ ...CHANNEL, ...body, Id: 'nch_2' })),
  updateNotificationChannel: vi.fn(async (id, body) => ({ ...CHANNEL, ...body })),
  testNotificationChannel: vi.fn(async () => DELIVERIES[1]),
  remove: vi.fn(async () => undefined),
  get: vi.fn(async () => ({ Id: 'evt_1', CameraId: 'cam_1', EventType: 'CameraOffline', StartUtc: '2026-12-14T02:14:07Z', EndUtc: '2026-12-14T02:14:07Z', Acknowledged: false, SnapshotUrl: null, Summary: null })),
  acknowledgeEvent: vi.fn(async (id, value) => ({ Id: id, Acknowledged: value })),
  getRelayStatus: vi.fn(async () => RELAY),
  registerRelay: vi.fn(async () => ({ ...RELAY, Enabled: true, Registered: true, ServerId: 'srv_1', LastContactUtc: new Date().toISOString() })),
  forgetRelay: vi.fn(async () => ({ ...RELAY, Enabled: true })),
  ...more
});
const show = (ui, apiClient) => renderWithProviders(ui, { auth: makeAuth({ apiClient }) });
const click = (name, where = screen) => fireEvent.click(where.getByRole('button', { name }));
const row = (name) => screen.getByText(name).closest('tr');

afterEach(async () => {
  await setActiveLocale('en');
});

describe('phones', () => {
  it('shows who gets alerts, which cameras, quiet hours, and how each phone is doing', async () => {
    show(<AlertPhonesView />, client({ getRelayStatus: vi.fn(async () => READY) }));
    expect(await screen.findByText('Pat iPhone')).toBeInTheDocument();
    expect(within(row('Pat iPhone')).getByText('10:00 PM to 7:00 AM')).toBeInTheDocument();
    expect(within(row('Pat iPhone')).getByText('Receiving')).toBeInTheDocument();
    expect(await within(row('Pat iPhone')).findByTitle('Driveway and Porch')).toHaveTextContent('2 cameras');
    expect(within(row('Kitchen tablet')).getByText(/^Paused until/)).toBeInTheDocument();
    expect(within(row('Kitchen tablet')).getByText('All')).toBeInTheDocument();
    expect(within(row('Old phone')).getByText('Failing')).toBeInTheDocument();
    expect(within(row('Old phone')).getByText('Expo said DeviceNotRegistered')).toBeInTheDocument();
    expect(within(row('Lost phone')).getByText('Token expired')).toBeInTheDocument();
    expect(screen.queryByText('Open the relay settings')).not.toBeInTheDocument();
  });

  it('says that phones get nothing while the relay is off, with a link to turn it on', async () => {
    show(<AlertPhonesView />, client());
    expect(await screen.findByText('Phones get no alerts while the Wink relay is off.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Open the relay settings' })).toHaveAttribute('href', '/dashboard/settings#notifications');
    await waitFor(() => expect(within(row('Pat iPhone')).getByText('Relay off')).toBeInTheDocument());
    expect(within(row('Lost phone')).getByText('Token expired')).toBeInTheDocument();
  });

  it('says that phones are not at the relay after this server was forgotten', async () => {
    show(<AlertPhonesView />, client({ getRelayStatus: vi.fn(async () => ({ ...RELAY, Enabled: true })) }));
    expect(await screen.findByText('Phones get no alerts until this server registers with the Wink relay.')).toBeInTheDocument();
    await waitFor(() => expect(within(row('Pat iPhone')).getByText('Not at the relay')).toBeInTheDocument());
  });

  it('says which phone the relay does not know while the relay works', async () => {
    const phones = PHONES.map((p) => (p.Id === 'ntd_2' ? { ...p, RelayRegistered: false } : p));
    show(<AlertPhonesView />, client({ getRelayStatus: vi.fn(async () => READY), list: vi.fn(async () => page(phones)) }));
    await waitFor(() => expect(within(row('Kitchen tablet')).getByText('Not at the relay')).toBeInTheDocument());
    expect(within(row('Pat iPhone')).getByText('Receiving')).toBeInTheDocument();
  });

  it('says why a phone with an expired token gets nothing, in its editor', async () => {
    show(<AlertPhonesView />, client({ getRelayStatus: vi.fn(async () => READY) }));
    fireEvent.click(await screen.findByText('Lost phone'));
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByText(/no longer accept this phone's push token/)).toBeInTheDocument();
    expect(dialog.getByRole('button', { name: 'Send a test alert' })).toBeDisabled();
  });

  it('says how to add a phone when there is none', async () => {
    show(<AlertPhonesView />, client({ list: vi.fn(async () => page([])) }));
    expect(await screen.findByText('No phones get alerts yet')).toBeInTheDocument();
    expect(screen.getByText('Open the Wink app on a phone, sign in, and turn on Alerts in More.')).toBeInTheDocument();
  });

  it('refuses half of a quiet range, and saves cameras, quiet hours, and a pause', async () => {
    const api = client();
    show(<AlertPhonesView />, api);
    fireEvent.click(await screen.findByText('Pat iPhone'));
    const dialog = within(await screen.findByRole('dialog'));
    await waitFor(() => expect(dialog.getByRole('checkbox', { name: 'Porch' })).toBeChecked());
    expect(dialog.getByRole('checkbox', { name: 'Garden' })).not.toBeChecked();
    expect(dialog.getByLabelText('From')).toHaveValue('22:00');
    fireEvent.change(dialog.getByLabelText('Until'), { target: { value: '' } });
    click('Save', dialog);
    expect(await dialog.findByText('Set both times, or neither.')).toBeInTheDocument();
    expect(api.updateNotificationDevice).not.toHaveBeenCalled();

    fireEvent.change(dialog.getByLabelText('Until'), { target: { value: '06:30' } });
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Garden' }));
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Porch' }));
    fireEvent.click(dialog.getByRole('switch', { name: 'A camera goes offline' }));
    fireEvent.change(dialog.getByLabelText('Pause alerts'), { target: { value: '1h' } });
    const before = Date.now();
    click('Save', dialog);
    await waitFor(() => expect(api.updateNotificationDevice).toHaveBeenCalled());
    const [id, body] = api.updateNotificationDevice.mock.calls[0];
    expect(id).toBe('ntd_1');
    expect(body).toMatchObject({ Name: 'Pat iPhone', AllCameras: false, CameraIds: ['cam_1', 'cam_3'], MotionAlerts: true, OfflineAlerts: false, QuietStartMinute: 1320, QuietEndMinute: 390 });
    expect(new Date(body.PausedUntilUtc).getTime() - before).toBeGreaterThanOrEqual(3600000 - 1000);
  });

  it('needs a camera when the phone only gets chosen ones, and sends no list for all cameras', async () => {
    const api = client();
    show(<AlertPhonesView />, api);
    fireEvent.click(await screen.findByText('Pat iPhone'));
    const dialog = within(await screen.findByRole('dialog'));
    await waitFor(() => expect(dialog.getByRole('checkbox', { name: 'Driveway' })).toBeChecked());
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Driveway' }));
    fireEvent.click(dialog.getByRole('checkbox', { name: 'Porch' }));
    click('Save', dialog);
    expect(await dialog.findByText('Choose at least one camera.')).toBeInTheDocument();
    fireEvent.click(dialog.getByRole('radio', { name: 'All cameras, including ones added later' }));
    expect(dialog.queryByRole('checkbox', { name: 'Driveway' })).toBeNull();
    click('Save', dialog);
    await waitFor(() => expect(api.updateNotificationDevice).toHaveBeenCalled());
    expect(api.updateNotificationDevice.mock.calls[0][1]).toMatchObject({ AllCameras: true, CameraIds: null, PausedUntilUtc: null });
  });

  it('removes a phone only after a confirm', async () => {
    const api = client();
    show(<AlertPhonesView />, api);
    fireEvent.click(await screen.findByText('Kitchen tablet'));
    click('Remove', within(await screen.findByRole('dialog')));
    const confirm = within(await screen.findByRole('dialog'));
    expect(confirm.getByText('Selected: Kitchen tablet.')).toBeInTheDocument();
    expect(api.removeNotificationDevice).not.toHaveBeenCalled();
    click('Remove', confirm);
    await waitFor(() => expect(api.removeNotificationDevice).toHaveBeenCalledWith('ntd_2'));
    expect(await screen.findByText('Removed Kitchen tablet.')).toBeInTheDocument();
  });

  it('says in a toast whether a test alert arrived', async () => {
    const testNotificationDevice = vi.fn().mockResolvedValueOnce({ ...DELIVERIES[0], Outcome: 'Delivered' }).mockResolvedValueOnce({ ...DELIVERIES[0], Outcome: 'Gone', Error: 'DeviceNotRegistered' });
    const api = client({ testNotificationDevice });
    show(<AlertPhonesView />, api);
    fireEvent.click(await screen.findByText('Pat iPhone'));
    const dialog = within(await screen.findByRole('dialog'));
    click('Send a test alert', dialog);
    expect(await screen.findByText('Test alert sent to Pat iPhone.')).toBeInTheDocument();
    await waitFor(() => expect(dialog.getByRole('button', { name: 'Send a test alert' })).toBeEnabled());
    click('Send a test alert', dialog);
    expect(await screen.findByText('The test alert to Pat iPhone did not arrive: Token expired.')).toBeInTheDocument();
    expect(screen.getByText('DeviceNotRegistered')).toBeInTheDocument();
    expect(testNotificationDevice).toHaveBeenCalledWith('ntd_1');
  });

  it('says why a phone fails in the person language, with the English detail as a fallback', async () => {
    const phones = [
      { ...PHONES[2], Id: 'ntd_5', Name: 'Den phone', LastFailureReason: 'RelayUnreachable', LastFailure: 'The relay could not register this phone: connection refused' },
      { ...PHONES[2], Id: 'ntd_6', Name: 'Hall phone', LastFailureReason: 'SomethingNewer', LastFailure: 'A reason from a newer server' }
    ];
    show(<AlertPhonesView />, client({ list: vi.fn(async () => page(phones)), getRelayStatus: vi.fn(async () => READY) }));
    await screen.findByText('Den phone');
    const reason = await within(row('Den phone')).findByText('The relay could not be reached.');
    expect(reason).toHaveAttribute('title', 'The relay could not register this phone: connection refused');
    expect(within(row('Hall phone')).getByText('A reason from a newer server')).toBeInTheDocument();
    await setActiveLocale('ar');
    expect(await within(row('Den phone')).findByText(TRANSLATIONS.ar.alerts.reasons.RelayUnreachable)).toBeInTheDocument();
  });

  it('reads right to left in Arabic', async () => {
    await setActiveLocale('ar');
    show(<AlertPhonesView />, client());
    expect(document.documentElement.dir).toBe('rtl');
    expect(await screen.findByRole('heading', { name: TRANSLATIONS.ar.alerts.phones.title })).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: TRANSLATIONS.ar.alerts.phones.quietHours })).toBeInTheDocument();
    expect(await screen.findByText(TRANSLATIONS.ar.alerts.status.expired)).toBeInTheDocument();
  });
});

describe('other ways', () => {
  it('changes the form with the type, makes a topic and a secret, and requires a webhook secret', async () => {
    const api = client({ list: vi.fn(async () => page([])) });
    show(<AlertChannelsView />, api);
    expect(await screen.findByText('No other ways yet')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'About ntfy' })).toHaveAttribute('href', 'https://ntfy.sh');
    click('Add');
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByLabelText(/^Server/)).toHaveValue('https://ntfy.sh');
    const topic = dialog.getByLabelText(/^Topic/).value;
    expect(topic).toMatch(/^wink-[a-z0-9]{20}$/);
    click('Make a random topic', dialog);
    expect(dialog.getByLabelText(/^Topic/).value).not.toBe(topic);
    expect(dialog.getByLabelText(/^Access token/)).toHaveValue('');

    click('Webhook', dialog);
    expect(dialog.queryByLabelText(/^Topic/)).toBeNull();
    expect(dialog.getByText('What your service receives')).toBeInTheDocument();
    expect(dialog.getByText(/"EventType": "Motion"/)).toBeInTheDocument();
    expect(dialog.getByText(/hashlib.sha256/)).toBeInTheDocument();
    fireEvent.change(dialog.getByLabelText(/^Name/), { target: { value: 'Hooks' } });
    fireEvent.change(dialog.getByLabelText(/^Address/), { target: { value: 'https://hooks.example.net/wink' } });
    click('Save', dialog);
    expect(await dialog.findByText('A webhook needs a signing secret.')).toBeInTheDocument();
    click('Make one', dialog);
    const secret = dialog.getByLabelText(/^Signing secret/);
    expect(secret.value).toMatch(/^[0-9a-f]{64}$/);
    expect(secret).toHaveAttribute('type', 'text');
    click('Save', dialog);
    await waitFor(() => expect(api.createNotificationChannel).toHaveBeenCalled());
    expect(api.createNotificationChannel.mock.calls[0][0]).toMatchObject({ Name: 'Hooks', Type: 'Webhook', Url: 'https://hooks.example.net/wink', Topic: null, Secret: secret.value, AllCameras: true, AttachSnapshot: false });
  });

  it('keeps a stored secret unless it is replaced or removed', async () => {
    const api = client();
    show(<AlertChannelsView />, api);
    fireEvent.click(await screen.findByText('Hooks'));
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByRole('button', { name: 'Webhook' })).toBeEnabled();
    expect(dialog.getByRole('button', { name: 'ntfy' })).toBeDisabled();
    expect(dialog.getByLabelText(/^Signing secret/)).toHaveAttribute('placeholder', 'Stored, ends in f00d. Leave empty to keep it.');
    click('Save', dialog);
    await waitFor(() => expect(api.updateNotificationChannel).toHaveBeenCalled());
    expect(api.updateNotificationChannel.mock.calls[0][1]).not.toHaveProperty('Secret');
  });

  it('tests a channel from its row and says why it failed', async () => {
    const api = client();
    show(<AlertChannelsView />, api);
    await screen.findByText('Hooks');
    fireEvent.click(within(row('Hooks')).getByRole('button', { name: /actions/i }));
    fireEvent.click(await screen.findByRole('menuitem', { name: 'Send a test alert' }));
    expect(await screen.findByText('The test alert to Hooks did not arrive: Failed.')).toBeInTheDocument();
    expect(screen.getByText('The receiver answered with HTTP 500.')).toBeInTheDocument();
  });
});

describe('recent alerts', () => {
  it('says why in the person language, with the end of quiet hours in the household time zone', async () => {
    const quiet = { ...DELIVERIES[0], Id: 'ntf_3', EventId: null, TargetName: 'Night phone', Outcome: 'Skipped', StatusCode: null, Error: 'Quiet hours until 2026-12-14 15:00:00Z.', Reason: 'QuietHours', ReasonUntilUtc: '2026-12-14T15:00:00Z' };
    const odd = { ...DELIVERIES[1], Id: 'ntf_4', TargetName: 'Odd hook', Error: 'Something only a newer server knows', Reason: 'SomethingNewer' };
    const api = client({ list: vi.fn(async () => page([quiet, odd, DELIVERIES[1]])), getSettings: vi.fn(async () => ({ Settings: { Cameras: { TimeZone: 'Asia/Tokyo' } } })) });
    show(<AlertHistoryView />, api);
    const time = formatDateTime('2026-12-14T15:00:00Z', 'en', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Asia/Tokyo' });
    expect(time).toMatch(/12\/15\/26/);
    await screen.findByText('Night phone');
    expect(await within(row('Night phone')).findByText('Quiet hours until ' + time + '.')).toBeInTheDocument();
    expect(within(row('Odd hook')).getByText('Something only a newer server knows')).toBeInTheDocument();
    expect(within(row('Hooks')).getByText('The receiver answered with HTTP 500.')).toHaveAttribute('title', 'HTTP 500: Server error');

    await setActiveLocale('ar');
    const arabic = TRANSLATIONS.ar.alerts.reasons.HttpStatus.replace('{{status}}', '500');
    expect(await within(row('Hooks')).findByText(arabic)).toBeInTheDocument();
  });

  it('filters by outcome and camera, and opens the event of a row', async () => {
    const api = client();
    show(<AlertHistoryView />, api);
    expect(await screen.findByText('Pat iPhone')).toBeInTheDocument();
    expect(screen.getByText('Test alert')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Outcome'), { target: { value: 'Failed' } });
    await waitFor(() => expect(api.list).toHaveBeenLastCalledWith('notifications/deliveries', expect.objectContaining({ outcome: 'Failed' })));
    await waitFor(() => expect(screen.getByLabelText('Camera')).toHaveTextContent('Porch'));
    fireEvent.change(screen.getByLabelText('Camera'), { target: { value: 'cam_2' } });
    await waitFor(() => expect(api.list).toHaveBeenLastCalledWith('notifications/deliveries', expect.objectContaining({ outcome: 'Failed', cameraId: 'cam_2' })));

    fireEvent.click(screen.getByText('Pat iPhone'));
    await waitFor(() => expect(api.get).toHaveBeenCalledWith('events', 'evt_1'));
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByText('Camera offline')).toBeInTheDocument();
    expect(dialog.getByText(/^Driveway, /)).toBeInTheDocument();
  });
});

describe('relay panel', () => {
  it('says what leaves the house before it turns on, then registers', async () => {
    const api = client();
    const onChange = vi.fn(async () => ({}));
    show(<RelayPanel includeNames onChange={onChange} />, api);
    const toggle = await screen.findByRole('switch', { name: 'Send alerts to the Wink app through the Wink relay' });
    await waitFor(() => expect(toggle).toBeEnabled());
    fireEvent.click(toggle);
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByText(/sees the phone's push address and the alert text \("Motion at Driveway"\)/)).toBeInTheDocument();
    expect(dialog.getByText(/Expo's push service/)).toBeInTheDocument();
    expect(dialog.getByText(/Neither sees pictures, video, or your address/)).toBeInTheDocument();
    const names = dialog.getByRole('checkbox', { name: 'Put camera names in alerts' });
    expect(names).toBeChecked();
    fireEvent.click(names);
    expect(dialog.getByText(/so camera names do not leave the house/)).toBeInTheDocument();
    expect(api.registerRelay).not.toHaveBeenCalled();
    click('Turn on', dialog);
    await waitFor(() => expect(api.registerRelay).toHaveBeenCalled());
    expect(onChange).toHaveBeenCalledWith({ 'Notifications.Relay.Enable': true, 'Notifications.IncludeCameraNames': false });
    expect(await screen.findByText('Registered with the Wink relay.')).toBeInTheDocument();
    expect(await screen.findByText('Connected')).toBeInTheDocument();
  });

  it('forgets this server at the relay after a confirm', async () => {
    const api = client({ getRelayStatus: vi.fn(async () => ({ ...RELAY, Enabled: true, Registered: true, ServerId: 'srv_1', DeviceCount: 2 })) });
    show(<RelayPanel includeNames onChange={vi.fn()} />, api);
    fireEvent.click(await screen.findByRole('button', { name: 'Forget this server at the relay' }));
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByText(/The relay deletes this server and its phones/)).toBeInTheDocument();
    click('Forget this server at the relay', dialog);
    await waitFor(() => expect(api.forgetRelay).toHaveBeenCalled());
    expect(await screen.findByText('The relay forgot this server.')).toBeInTheDocument();
  });

  it('shows an unreachable relay inline with the message', async () => {
    const api = client({
      getRelayStatus: vi.fn(async () => ({ ...RELAY, Enabled: true, Registered: false, LastError: 'Connection refused' })),
      registerRelay: vi.fn(async () => Promise.reject(new ApiError({ status: 503, message: 'The relay did not answer.' })))
    });
    show(<RelayPanel includeNames onChange={vi.fn()} />, api);
    expect(await screen.findByText('Last error from the relay: Connection refused')).toBeInTheDocument();
    expect(screen.getByText('Cannot reach the relay')).toBeInTheDocument();
    click('Register again');
    expect(await screen.findByText(/The relay did not answer\./)).toBeInTheDocument();
  });

  it('does not say registered when an already registered server cannot reach the relay', async () => {
    const down = { ...RELAY, Enabled: true, Registered: true, ServerId: null, LastError: 'The relay could not be reached: Connection refused', DeviceCount: 2 };
    const api = client({ getRelayStatus: vi.fn(async () => down), registerRelay: vi.fn(async () => down) });
    show(<RelayPanel includeNames onChange={vi.fn()} />, api);
    expect(await screen.findByText('Registered')).toBeInTheDocument();
    expect(screen.queryByText('Not registered')).not.toBeInTheDocument();
    click('Register again');
    expect(await screen.findByText('Could not reach the Wink relay.')).toBeInTheDocument();
    expect(screen.queryByText('Registered with the Wink relay.')).not.toBeInTheDocument();
  });

  it('says when the status cannot be read', async () => {
    const api = client({ getRelayStatus: vi.fn(async () => Promise.reject(new ApiError({ status: 503, message: 'Relay is off.' }))) });
    show(<RelayPanel includeNames onChange={vi.fn()} />, api);
    expect(await screen.findByText(/Could not get the status of the relay\..*Relay is off\./)).toBeInTheDocument();
  });
});

describe('alert settings', () => {
  it('shows the Alerts section with the relay panel when the server has alerts', async () => {
    const settings = JSON.parse(readFileSync(join(__dirname, '..', '..', '..', 'docker', 'wink.json'), 'utf8'));
    settings.Notifications = { Enable: true, CooldownSeconds: 120, IncludeCameraNames: true, SendTimeoutMs: 10000, MaxAttempts: 3, SnapshotWaitSeconds: 5, WebhookLinkMinutes: 60, DeliveryRetentionDays: 30, PublicUrl: null, Relay: { Enable: false, Url: 'https://relay.usewink.net', AccessKey: null, SecretKey: null } };
    const api = client({
      getSettings: vi.fn(async () => ({ Settings: settings, Fields: [], RestartRequired: false })),
      updateSettings: vi.fn(async (s) => ({ Settings: s, Fields: [], RestartRequired: false })),
      listAiConnections: vi.fn(async () => page([]))
    });
    show(<SettingsView />, api);
    expect(await screen.findByRole('group', { name: 'Alerts' })).toBeInTheDocument();
    expect(screen.getByText('Wink relay')).toBeInTheDocument();
    expect(await screen.findByRole('switch', { name: 'Send alerts to the Wink app through the Wink relay' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Phones and other ways to get alerts' })).toHaveAttribute('href', '/dashboard/alerts');
  });
});
