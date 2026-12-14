import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { PERSON, makeAuth, renderWithProviders } from '../test/render';
import { ApiError } from '../shared/client';
import CameraModal from '../components/CameraModal';
import DayTimeline from '../components/DayTimeline';
import { guessNetwork } from '../components/DiscoveryPanel';
import PasswordPrompt from '../components/PasswordPrompt';
import RangePanel from '../components/RangePanel';
import AiView from './AiView';
import CamerasView from './CamerasView';
import ClipsView from './ClipsView';
import CredentialsView from './CredentialsView';

const CAMERA = { Id: 'cam_1', Name: 'Front door', Hostname: '10.0.0.2', OnvifPort: 80, Username: 'viewer', HasPassword: true, MainStreamUrl: 'rtsp://10.0.0.2/main', RecordingMode: 'Continuous', Status: 'Online', IsNew: false, Active: true };
const FOUND = { ...CAMERA, Id: 'cam_2', Name: 'Reolink RLC-520A', Manufacturer: 'Reolink', Model: 'RLC-520A', FirmwareVersion: 'v3.1', Hostname: '10.0.0.30', HasPassword: false, MainStreamUrl: null, Status: 'NeedsSignIn', IsNew: true };
const DISCOVERY = { Enabled: true, Running: false, IntervalSeconds: 60, LastRunUtc: new Date().toISOString(), CamerasSeen: 1, CamerasAdded: 1, Networks: ['10.0.0.0/24'], NeedsNetwork: false, Message: null };
const page = (items) => ({ items, totalCount: items.length });
const client = (more = {}) => ({
  list: vi.fn(async () => page([])),
  listCameras: vi.fn(async () => page([CAMERA])),
  create: vi.fn(async () => ({})),
  update: vi.fn(async () => ({})),
  remove: vi.fn(async () => undefined),
  getDiscovery: vi.fn(async () => DISCOVERY),
  getServerInfo: vi.fn(async () => ({ RecordingRetentionHours: 168, ClipRetentionDays: 90 })),
  getSnapshot: vi.fn(async () => Promise.reject(new ApiError({ status: 404 }))),
  ...more
});
const show = (ui, apiClient, more = {}) => renderWithProviders(ui, { auth: makeAuth({ apiClient, ...more }) });
const click = (name, where = screen) => fireEvent.click(where.getByRole('button', { name }));
const type = (label, value, where = screen) => fireEvent.change(where.getByLabelText(label), { target: { value } });

beforeEach(() => sessionStorage.clear());

describe('camera form', () => {
  const open = (camera, api) => show(<CameraModal camera={camera} onClose={() => {}} onSaved={() => {}} />, api);

  it('refuses a missing name and an address that is not video', async () => {
    const api = client();
    open({}, api);
    type(/^Main stream/, 'ftp://nope');
    click('Save');
    expect((await screen.findAllByRole('alert')).length).toBeGreaterThanOrEqual(1);
    expect(api.create).not.toHaveBeenCalled();
  });

  it('keeps the stored password when it was not touched, and sends no retention', async () => {
    const api = client();
    open(CAMERA, api);
    click('Save');
    await waitFor(() => expect(api.update).toHaveBeenCalled());
    const body = api.update.mock.calls[0][2];
    expect(body.Password).toBeNull();
    expect(body).not.toHaveProperty('RetentionDays');
  });

  it('sends the motion area and how long video without motion is kept', async () => {
    const api = client();
    open({ ...CAMERA, MotionEnabled: true, MotionSensitivity: 50, MotionZones: null, StillRetentionHours: null }, api);
    fireEvent.click(screen.getByRole('tab', { name: 'Recording' }));
    const still = await screen.findByLabelText('Keep video without motion');
    await waitFor(() => expect(within(still).getByRole('option', { name: 'All of it, for 7 days' })).toBeInTheDocument());
    fireEvent.change(still, { target: { value: '24' } });
    fireEvent.click(screen.getByRole('tab', { name: 'Motion' }));
    expect(screen.getByText(/Use 50 for balanced sensitivity/)).toBeInTheDocument();
    fireEvent.pointerDown(screen.getByRole('gridcell', { name: 'Row 1, column 1' }), { button: 0, pointerType: 'mouse' });
    fireEvent.pointerUp(screen.getByRole('gridcell', { name: 'Row 1, column 1' }));
    click('Save');
    await waitFor(() => expect(api.update).toHaveBeenCalled());
    const body = api.update.mock.calls[0][2];
    expect(body.StillRetentionHours).toBe(24);
    expect(body.MotionZones).toBe('0' + '1'.repeat(143));
  });

  it('refuses to save a motion area with nothing in it', async () => {
    const api = client();
    open({ ...CAMERA, MotionEnabled: true }, api);
    fireEvent.click(screen.getByRole('tab', { name: 'Motion' }));
    click('Ignore everything');
    click('Save');
    expect(await screen.findByText('Leave at least one part of the picture watched.')).toBeInTheDocument();
    expect(api.update).not.toHaveBeenCalled();
    click('Watch everything');
    click('Save');
    await waitFor(() => expect(api.update).toHaveBeenCalled());
    expect(api.update.mock.calls[0][2].MotionZones).toBeNull();
  });

  it('keeps all video when motion detection is off', async () => {
    open({ ...CAMERA, MotionEnabled: false }, client());
    fireEvent.click(screen.getByRole('tab', { name: 'Recording' }));
    expect(await screen.findByLabelText('Keep video without motion')).toBeDisabled();
    expect(screen.getByText('Needs motion detection. While it is off, all video is kept.')).toBeInTheDocument();
  });

  it('asks for the password again when the camera moves to another host', async () => {
    const api = client();
    open(CAMERA, api);
    type(/^Main stream/, 'rtsp://10.9.9.9/main');
    expect(await screen.findByLabelText(/password/i)).toBeInTheDocument();
    click('Save');
    expect(api.update).not.toHaveBeenCalled();
  });
});

describe('cameras page', () => {
  it('puts a new camera first, and names and signs in to it in one step', async () => {
    const signInCamera = vi.fn().mockRejectedValueOnce(new ApiError({ status: 422, message: 'Wrong password.' })).mockResolvedValue({ ...FOUND, Name: 'Porch', IsNew: false, Status: 'Online' });
    const api = client({ signInCamera, listCameras: vi.fn(async () => page([CAMERA, FOUND])) });
    show(<CamerasView />, api);
    fireEvent.click(await screen.findByRole('button', { name: 'Set up' }));
    const dialog = within(await screen.findByRole('dialog'));
    expect(dialog.getByText('10.0.0.30')).toBeInTheDocument();
    type('What do you call it?', 'Porch', dialog);
    type('Camera password', 'bad', dialog);
    click('Sign in', dialog);
    expect(await dialog.findByText('Wrong password.')).toBeInTheDocument();
    type('Camera password', 'good', dialog);
    click('Sign in', dialog);
    await waitFor(() => expect(signInCamera).toHaveBeenCalledTimes(2));
    expect(signInCamera.mock.calls[1]).toEqual(['cam_2', expect.objectContaining({ Name: 'Porch', Password: 'good' })]);
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull());
  });

  it('asks for the network when the server does not know it, and saves only a valid one', async () => {
    const setDiscoveryNetworks = vi.fn(async (networks) => ({ ...DISCOVERY, Networks: networks }));
    const api = client({ setDiscoveryNetworks, getDiscovery: vi.fn(async () => ({ ...DISCOVERY, Networks: [], NeedsNetwork: true })) });
    show(<CamerasView />, api, { serverUrl: 'http://192.168.7.9:8800' });
    const field = await screen.findByLabelText('Camera network');
    expect(field).toHaveValue('192.168.7.0/24');
    fireEvent.change(field, { target: { value: 'home' } });
    click('Search this network');
    expect(await screen.findByRole('alert')).toHaveTextContent('192.168.1.0/24');
    expect(setDiscoveryNetworks).not.toHaveBeenCalled();
    fireEvent.change(field, { target: { value: '192.168.7.0/24, 10.1.0.0/24' } });
    click('Search this network');
    await waitFor(() => expect(setDiscoveryNetworks).toHaveBeenCalledWith(['192.168.7.0/24', '10.1.0.0/24']));
  });

  it('offers no network for a public or local address', () => {
    expect(guessNetwork('http://8.8.8.8:8800')).toBe('');
    expect(guessNetwork('http://127.0.0.1:8800')).toBe('');
  });
});

describe('default password', () => {
  it('asks once per browser session, and only while the password is the first one', () => {
    const asked = { principal: { ...PERSON, PasswordIsDefault: true } };
    const first = show(<PasswordPrompt />, client(), asked);
    click('Later');
    expect(screen.queryByRole('button', { name: 'Change password' })).toBeNull();
    first.unmount();
    const second = show(<PasswordPrompt />, client(), asked);
    expect(screen.queryByRole('button', { name: 'Change password' })).toBeNull();
    second.unmount();
    sessionStorage.clear();
    show(<PasswordPrompt />, client());
    expect(screen.queryByRole('button', { name: 'Change password' })).toBeNull();
  });
});

describe('timeline', () => {
  const from = new Date(2026, 5, 1).getTime();
  const day = { from, to: from + 86400000 };
  const spans = [{ StartUtc: new Date(from).toISOString(), EndUtc: new Date(from + 7200000).toISOString() }];
  const props = { day, view: day, spans, events: [], time: from + 3600000, now: day.to, selection: null, onSeek: vi.fn(), onSelect: vi.fn(), onViewChange: vi.fn() };
  beforeEach(() => vi.clearAllMocks());

  it('moves with the keyboard and stays inside the day', () => {
    show(<DayTimeline {...props} />, null);
    const slider = screen.getByRole('slider', { name: 'Time of day' });
    for (const key of ['ArrowRight', 'PageDown', 'End']) fireEvent.keyDown(slider, { key });
    fireEvent.keyDown(slider, { key: 'ArrowLeft', shiftKey: true });
    expect(props.onSeek.mock.calls.map(([t]) => t - from)).toEqual([3610000, 0, 7190000, 3540000]);
    fireEvent.keyDown(slider, { key: '+' });
    const view = props.onViewChange.mock.calls[0][0];
    expect(view.to - view.from).toBe(43200000);
  });

  it('goes to a moment on a click, and selects a part on a drag', () => {
    // A track 1000 pixels wide shows the whole day: one pixel is 86.4 seconds.
    const box = vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ left: 0, top: 0, width: 1000, height: 40, right: 1000, bottom: 40 });
    HTMLElement.prototype.setPointerCapture = vi.fn();
    try {
      show(<DayTimeline {...props} />, null);
      const track = screen.getByRole('slider', { name: 'Time of day' });
      fireEvent.pointerDown(track, { button: 0, clientX: 500, pointerId: 1 });
      fireEvent.pointerUp(track, { clientX: 500, pointerId: 1 });
      expect(props.onSeek).toHaveBeenLastCalledWith(from + 43200000);
      expect(props.onSelect).not.toHaveBeenCalled();

      fireEvent.pointerDown(track, { button: 0, clientX: 300, pointerId: 1 });
      fireEvent.pointerMove(track, { clientX: 200, pointerId: 1 });
      fireEvent.pointerUp(track, { clientX: 200, pointerId: 1 });
      expect(props.onSelect).toHaveBeenLastCalledWith({ from: from + 17280000, to: from + 25920000 });
      expect(props.onSeek).toHaveBeenCalledTimes(1);
    } finally {
      box.mockRestore();
      delete HTMLElement.prototype.setPointerCapture;
    }
  });

  it('moves each end of the selection, but never past the other', () => {
    show(<DayTimeline {...props} selection={{ from: from + 10000, to: from + 11000 }} />, null);
    fireEvent.keyDown(screen.getByRole('slider', { name: 'Start of the selection' }), { key: 'ArrowRight' });
    expect(props.onSelect).toHaveBeenLastCalledWith({ from: from + 10000, to: from + 11000 });
    fireEvent.keyDown(screen.getByRole('slider', { name: 'End of the selection' }), { key: 'PageUp' });
    expect(props.onSelect).toHaveBeenLastCalledWith({ from: from + 10000, to: from + 71000 });
    expect(props.onSeek).not.toHaveBeenCalled();
  });
});

describe('selection', () => {
  const from = new Date(2026, 5, 1).getTime();
  const day = { from, to: from + 86400000 };
  const spans = [{ StartUtc: new Date(from).toISOString(), EndUtc: new Date(from + 7200000).toISOString() }];
  const panel = (api, more = {}) => show(<RangePanel cameraId="cam_1" dayKey="2026-06-01" day={day} spans={spans} selection={{ from: from + 60000, to: from + 120000 }} maxMinutes={60} onChange={() => {}} onClose={() => {}} onPlay={() => {}} onDelete={() => {}} {...more} />, api);

  it('saves the exact times as a clip', async () => {
    const api = client({ createClip: vi.fn(async () => ({ Id: 'clp_1', Status: 'Processing' })) });
    panel(api);
    type('Clip name', ' Visitors ');
    click('Save clip');
    await waitFor(() => expect(api.createClip).toHaveBeenCalledWith({ CameraId: 'cam_1', StartUtc: new Date(from + 60000).toISOString(), EndUtc: new Date(from + 120000).toISOString(), Name: 'Visitors' }));
    expect(await screen.findByRole('link', { name: 'Open clips' })).toBeInTheDocument();
  });

  it('saves the part as a clip and shows its public link', async () => {
    const api = client({ createClip: vi.fn(async () => ({ Id: 'clp_1', Name: 'Front door', CameraName: 'Front door', Status: 'Processing' })), shareClip: vi.fn(async () => ({ Id: 'clp_1', Name: 'Front door', CameraName: 'Front door', Status: 'Processing', ShareToken: 'abcdefghijklmnopqrstuvwxyz012345' })) });
    panel(api);
    click('Share link');
    await waitFor(() => expect(api.shareClip).toHaveBeenCalledWith('clp_1'));
    expect(await screen.findByDisplayValue('http://localhost:3000/share/abcdefghijklmnopqrstuvwxyz012345')).toBeInTheDocument();
    expect(screen.getByText(/still being saved/)).toBeInTheDocument();
  });

  it('takes typed times, and midnight as the end of the day', () => {
    const onChange = vi.fn();
    panel(client(), { onChange });
    const end = screen.getByLabelText('To');
    fireEvent.change(end, { target: { value: '00:30:15' } });
    fireEvent.blur(end);
    expect(onChange).toHaveBeenLastCalledWith({ from: from + 60000, to: from + 1815000 });
    fireEvent.change(end, { target: { value: '00:00:00' } });
    fireEvent.blur(end);
    expect(onChange).toHaveBeenLastCalledWith({ from: from + 60000, to: day.to });
  });

  it('refuses a part without video and one that is too long', () => {
    const { unmount } = panel(client(), { selection: { from: from + 7300000, to: from + 7400000 } });
    expect(screen.getByRole('button', { name: 'Save clip' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Delete video' })).toBeDisabled();
    unmount();
    panel(client(), { selection: { from, to: from + 3700000 } });
    expect(screen.getByRole('button', { name: 'Save clip' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Delete video' })).toBeEnabled();
  });
});

describe('clips page', () => {
  const clip = (more) => ({ Id: 'clp_1', CameraId: 'cam_1', CameraName: 'Front door', Name: 'Delivery', StartUtc: '2026-12-11T10:00:00Z', EndUtc: '2026-12-11T10:01:00Z', DurationMs: 60000, SizeBytes: 1000, Status: 'Ready', StatusMessage: null, ExpiresUtc: null, CreatedUtc: '2026-12-11T10:00:00Z', ...more });

  it('shows state, and plays only clips that are ready', async () => {
    const api = client({ list: vi.fn(async (kind) => page(kind === 'clips' ? [clip(), clip({ Id: 'clp_2', Name: 'Bad', Status: 'Failed', StatusMessage: 'No video files.' }), clip({ Id: 'clp_3', Name: 'New', Status: 'Processing' })] : [])) });
    show(<ClipsView />, api);
    expect(await screen.findByRole('button', { name: 'Play Delivery' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Play Bad' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Play New' })).toBeDisabled();
    expect(screen.getByText('No video files.')).toBeInTheDocument();
    expect(await screen.findByText(/Clips are kept for 90 days/)).toBeInTheDocument();
  });
});

describe('AI page', () => {
  it('never shows a stored secret, and sends only what changed', async () => {
    const catalog = { Providers: [{ Provider: 'OpenAi', Name: 'OpenAI', Kind: 'Endpoint', Capabilities: [], Fields: [{ Name: 'ApiKey', Label: 'API key', Type: 'Secret', Required: true, Default: null, Options: [], ShowWhenField: null, ShowWhenValue: null }] }] };
    const connection = { Id: 'aic_1', Name: 'Cloud', Kind: 'Endpoint', Provider: 'OpenAi', Model: null, Active: true, Fields: {}, SecretNames: ['ApiKey'] };
    const api = client({ getAiCatalog: vi.fn(async () => catalog), listAiConnections: vi.fn(async () => page([connection])) });
    show(<AiView />, api);
    fireEvent.click(await screen.findByRole('button', { name: 'Edit' }));
    const dialog = within(screen.getByRole('dialog'));
    const key = dialog.getByLabelText(/^API key/);
    expect(key).toHaveValue('');
    expect(key).toHaveAttribute('placeholder', 'Stored, leave empty to keep');
    type('Model', 'm2', dialog);
    click('Save', dialog);
    await waitFor(() => expect(api.update).toHaveBeenCalledWith('ai/connections', 'aic_1', { Name: 'Cloud', Provider: 'OpenAi', Model: 'm2', Active: true, Fields: {}, Secrets: {} }));
  });
});

describe('record list', () => {
  it('shows the server error with a way to try again', async () => {
    const api = client({ list: vi.fn(async () => Promise.reject(new ApiError({ status: 500, message: 'Broken', requestId: 'req_7' }))) });
    show(<CredentialsView />, api);
    expect((await screen.findAllByRole('alert')).length).toBeGreaterThan(0);
    expect(screen.getByText(/req_7/)).toBeInTheDocument();
  });
});
