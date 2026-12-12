import { describe, expect, it, vi } from 'vitest';
import { can, canTenantWide } from './access';
import { addressChanged, isStreamUrl, streamHost } from './cameraUrl';
import { ApiError, WinkClient, buildQuery, isInsecureUrl, isServerUrl, normalizeBaseUrl } from './client';

const grant = (ResourceType, Operation, more = {}) => ({ RoleName: 'r', ResourceType, Operation, PermissionType: 'Permit', Scope: 'Tenant', ResourceId: null, ...more });
const person = (...Permissions) => ({ IsAdmin: false, IsTenantAdmin: false, Permissions });

describe('permissions', () => {
  it('gives administrators everything and strangers nothing', () => {
    expect(can({ ...person(), IsAdmin: true }, 'Camera', 'Delete')).toBe(true);
    expect(can({ ...person(), IsTenantAdmin: true }, 'User', 'Admin')).toBe(true);
    expect(can(null, 'Camera', 'Read')).toBe(false);
    expect(can(person(), 'Camera', 'Read')).toBe(false);
  });

  it('treats Write as create, update, and delete, but not read', () => {
    const p = person(grant('Camera', 'Write'));
    expect(['Create', 'Update', 'Delete'].every((op) => can(p, 'Camera', op))).toBe(true);
    expect(can(p, 'Camera', 'Read')).toBe(false);
    expect(can(p, 'User', 'Create')).toBe(false);
  });

  it('limits a permission on one camera to that camera', () => {
    const p = person(grant('Camera', 'Read', { Scope: 'Resource', ResourceId: 'cam_1' }));
    expect(can(p, 'Camera', 'Read', 'cam_1')).toBe(true);
    expect(can(p, 'Camera', 'Read', 'cam_2')).toBe(false);
    expect(can(p, 'Camera', 'Read')).toBe(true);
    expect(canTenantWide(p, 'Camera', 'Read')).toBe(false);
  });

  it('lets a denial win', () => {
    const p = person(grant('All', 'All'), grant('Camera', 'Read', { PermissionType: 'Deny', Scope: 'Resource', ResourceId: 'cam_2' }));
    expect(can(p, 'Camera', 'Read', 'cam_2')).toBe(false);
    expect(can(p, 'Camera', 'Read', 'cam_1')).toBe(true);
    expect(can(person(grant('All', 'All'), grant('Event', 'All', { PermissionType: 'Deny' })), 'Event', 'Read')).toBe(false);
  });
});

describe('camera addresses', () => {
  it('accepts stream URLs only', () => {
    expect(['rtsp://10.0.0.2/a', 'rtsps://cam:322/x', 'http://10.0.0.2/v.m3u8', ' rtsp://u:p@cam/1 '].every(isStreamUrl)).toBe(true);
    expect(['', null, 'file:///etc/passwd', 'rtsp://', 'rtsp://user:pw@', '10.0.0.2'].some(isStreamUrl)).toBe(false);
  });

  it('reads the host without credentials or port', () => {
    expect(streamHost('rtsp://user:p@ss@Cam.Local:554/a')).toBe('cam.local');
    expect(streamHost('rtsp://[fe80::1]:554/a')).toBe('fe80::1');
  });

  it('notices a new host but not a new path', () => {
    const before = { Hostname: '10.0.0.2', MainStreamUrl: 'rtsp://10.0.0.2/a' };
    expect(addressChanged(before, { ...before, MainStreamUrl: 'rtsp://10.0.0.2:8554/b' })).toBe(false);
    expect(addressChanged(before, { ...before, SubStreamUrl: 'rtsp://10.0.0.3/b' })).toBe(true);
  });
});

describe('server addresses', () => {
  it('normalizes and checks them', () => {
    expect(normalizeBaseUrl(' http://a:8800// ')).toBe('http://a:8800');
    expect(isServerUrl('ftp://a')).toBe(false);
    expect(isInsecureUrl('http://192.168.1.5:8800')).toBe(true);
    expect(isInsecureUrl('http://127.0.0.1:8800')).toBe(false);
    expect(isInsecureUrl('https://wink.example.com')).toBe(false);
    expect(buildQuery({ a: 1, b: '', c: null, d: false })).toBe('?a=1&d=false');
  });
});

describe('client', () => {
  const reply = (status, body) => vi.fn(async () => new Response(body === null ? null : JSON.stringify(body), { status }));

  it('sends the token, tenant, and language', async () => {
    const fetchImpl = reply(200, { Objects: [], TotalRecords: 0 });
    await new WinkClient('http://s/', 'tok', { fetchImpl, tenantId: 'ten_2', locale: 'de' }).list('cameras', { search: 'a b' });
    const [url, init] = fetchImpl.mock.calls[0];
    expect(url).toBe('http://s/api/v1/cameras?search=a+b');
    expect(init.headers).toMatchObject({ Authorization: 'Bearer tok', 'x-tenant-guid': 'ten_2', 'Accept-Language': 'de' });
  });

  it('turns error bodies and dropped connections into ApiError', async () => {
    const onUnauthorized = vi.fn();
    const refused = new WinkClient('http://s', 'tok', { onUnauthorized, fetchImpl: reply(401, { Error: 'AuthenticationFailed', Message: 'No.', RequestId: 'req_1' }) });
    await expect(refused.whoAmI()).rejects.toMatchObject({ status: 401, code: 'AuthenticationFailed', message: 'No.', requestId: 'req_1' });
    expect(onUnauthorized).toHaveBeenCalledOnce();
    const down = new WinkClient('http://s', null, { fetchImpl: vi.fn(async () => Promise.reject(new TypeError('fail'))) });
    const error = await down.getHealth().catch((e) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error.network).toBe(true);
  });

  it('does not end the session or send a token when a sign-in is refused', async () => {
    const onUnauthorized = vi.fn();
    const fetchImpl = reply(401, {});
    await new WinkClient('http://s', 'old', { fetchImpl, onUnauthorized }).signIn({ email: 'a@b', password: 'x' }).catch(() => undefined);
    expect(onUnauthorized).not.toHaveBeenCalled();
    expect(fetchImpl.mock.calls[0][1].headers.Authorization).toBeUndefined();
  });
});
