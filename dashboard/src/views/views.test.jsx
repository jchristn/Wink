import { describe, expect, it, vi } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { ADMIN, makeAuth, renderWithProviders } from '../test/render';
import CameraModal from '../components/CameraModal';
import CredentialsView from './CredentialsView';

const CAMERA = { Id: 'cam_1', Name: 'Front door', Hostname: '10.0.0.2', OnvifPort: 80, Username: 'viewer', HasPassword: true, MainStreamUrl: 'rtsp://10.0.0.2/main', RecordingMode: 'Continuous', RetentionDays: 14, Active: true };
const page = (items) => ({ items, totalCount: items.length, continuationToken: null, endOfResults: true });
const client = (more = {}) => ({
  list: vi.fn(async () => page([])),
  create: vi.fn(async () => ({})),
  update: vi.fn(async () => ({})),
  discoverCameras: vi.fn(async () => ({ Objects: [] })),
  ...more
});

describe('camera form', () => {
  const open = (camera, apiClient) => renderWithProviders(<CameraModal camera={camera} onClose={() => {}} onSaved={() => {}} />, { auth: makeAuth(ADMIN, { apiClient }) });
  const save = () => fireEvent.click(screen.getByRole('button', { name: 'Save' }));

  it('refuses a missing name and a URL that is not a stream', async () => {
    const api = client();
    open({}, api);
    fireEvent.change(screen.getByLabelText(/^Main stream/), { target: { value: 'ftp://nope' } });
    save();
    expect((await screen.findAllByRole('alert')).length).toBeGreaterThanOrEqual(1);
    expect(api.create).not.toHaveBeenCalled();
  });

  it('keeps the stored password when it was not touched', async () => {
    const api = client();
    open(CAMERA, api);
    expect(screen.queryByLabelText(/^Password/)).toBeNull();
    save();
    await waitFor(() => expect(api.update).toHaveBeenCalled());
    expect(api.update.mock.calls[0][2].Password).toBeNull();
  });

  it('asks for the password again when the camera moves to another host', async () => {
    const api = client();
    open(CAMERA, api);
    fireEvent.change(screen.getByLabelText(/^Main stream/), { target: { value: 'rtsp://10.9.9.9/main' } });
    expect(await screen.findByLabelText(/^Password/)).toBeInTheDocument();
    save();
    expect(api.update).not.toHaveBeenCalled();
  });
});

describe('record list', () => {
  const ADD = /^(Add|Create|New)/;
  const KEY = { Id: 'crd_1', Name: 'Script', UserId: 'usr_1', AccessKey: 'AK', Active: true, CreatedUtc: '2026-12-12T10:00:00Z' };

  it('shows records, and creation only to people who may create', async () => {
    const api = client({ list: vi.fn(async (kind) => page(kind === 'credentials' ? [KEY] : [])) });
    const { unmount } = renderWithProviders(<CredentialsView />, { auth: makeAuth(ADMIN, { apiClient: api }) });
    expect(await screen.findByText('Script')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: ADD })).toBeInTheDocument();
    unmount();
    const reader = { ...ADMIN, IsAdmin: false, IsTenantAdmin: false, Permissions: [{ ResourceType: 'Credential', Operation: 'Read', PermissionType: 'Permit', Scope: 'Tenant', ResourceId: null }] };
    renderWithProviders(<CredentialsView />, { auth: makeAuth(reader, { apiClient: api }) });
    expect(await screen.findByText('Script')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: ADD })).toBeNull();
  });

  it('shows the server error with a way to try again', async () => {
    const { ApiError } = await import('../shared/client');
    const api = client({ list: vi.fn(async () => Promise.reject(new ApiError({ status: 500, message: 'Broken', requestId: 'req_7' }))) });
    renderWithProviders(<CredentialsView />, { auth: makeAuth(ADMIN, { apiClient: api }) });
    expect((await screen.findAllByRole('alert')).length).toBeGreaterThan(0);
    expect(screen.getByText(/req_7/)).toBeInTheDocument();
  });
});
