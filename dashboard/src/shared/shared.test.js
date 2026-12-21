import { describe, expect, it, vi } from 'vitest';
import { isEnvironmentName, isFieldShown } from './ai';
import { addressChanged, isStreamUrl, streamHost } from './cameraUrl';
import { ApiError, WinkClient, buildQuery, isInsecureUrl, isServerUrl, normalizeBaseUrl } from './client';
import { MOTION_CELLS, countZones, formatZones, paintZones, parseZones, stillRetentionChoices, zoneIndex } from './motionZones';
import { isNetwork, isPrivateIpv4, suggestNetwork } from './network';

describe('motion areas', () => {
  it('reads the whole picture from null, empty, or malformed text', () => {
    for (const v of [null, undefined, '', '01', 'x'.repeat(MOTION_CELLS)]) expect(countZones(parseZones(v))).toBe(MOTION_CELLS);
    const text = '0'.repeat(16) + '1'.repeat(MOTION_CELLS - 16);
    expect(countZones(parseZones(text))).toBe(MOTION_CELLS - 16);
    expect(formatZones(parseZones(text))).toBe(text);
  });

  it('writes the whole picture as null and keeps an empty area as text', () => {
    expect(formatZones(new Array(MOTION_CELLS).fill(true))).toBeNull();
    expect(formatZones(new Array(MOTION_CELLS).fill(false))).toBe('0'.repeat(MOTION_CELLS));
    expect(() => formatZones([true])).toThrow();
  });

  it('paints the rectangle between two cells in either direction', () => {
    const none = new Array(MOTION_CELLS).fill(false);
    const painted = paintZones(none, zoneIndex(3, 5), zoneIndex(1, 2), true);
    expect(countZones(painted)).toBe(3 * 4);
    expect(painted[zoneIndex(2, 3)]).toBe(true);
    expect(painted[zoneIndex(0, 3)]).toBe(false);
    expect(countZones(paintZones(painted, zoneIndex(1, 2), zoneIndex(1, 2), false))).toBe(11);
  });

  it('offers still-video periods shorter than the retention, and keeps a custom one', () => {
    expect(stillRetentionChoices(24, null)).toEqual([null, 0, 6, 12]);
    expect(stillRetentionChoices(168, 30)).toEqual([null, 0, 6, 12, 24, 30, 48, 72]);
    expect(stillRetentionChoices(null, undefined)).toContain(168);
  });
});

describe('camera networks', () => {
  it('suggests the network of a private address only', () => {
    expect(suggestNetwork('192.168.1.20')).toBe('192.168.1.0/24');
    expect(suggestNetwork('172.16.9.1')).toBe('172.16.9.0/24');
    expect(['127.0.0.1', '172.32.0.1', '8.8.8.8', 'wink.local', '192.168.1.300', '', null].map(suggestNetwork).every((n) => n === null)).toBe(true);
    expect(isPrivateIpv4('10.0.0.1')).toBe(true);
  });

  it('checks networks', () => {
    expect(['192.168.1.0/24', ' 10.0.0.0/8 '].every(isNetwork)).toBe(true);
    expect(['192.168.1.0', '192.168.1.0/33', '1.2.3/24', '1.2.3.4/24/1', '', null].some(isNetwork)).toBe(false);
  });
});

describe('AI forms', () => {
  it('shows a field when the field it depends on has one of its values, its default included', () => {
    const mode = { Name: 'Auth', Default: 'ApiKey' };
    const key = { Name: 'Key', ShowWhenField: 'Auth', ShowWhenValue: 'ApiKey|Both' };
    expect(isFieldShown(key, {}, [mode, key])).toBe(true);
    expect(isFieldShown(key, { Auth: 'Both' }, [mode, key])).toBe(true);
    expect(isFieldShown(key, { Auth: 'Profile' }, [mode, key])).toBe(false);
    expect(isFieldShown(mode, {}, [mode, key])).toBe(true);
    expect(isEnvironmentName('MY_KEY1')).toBe(true);
    expect(isEnvironmentName('1 KEY')).toBe(false);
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

  it('sends the token and language', async () => {
    const fetchImpl = reply(200, { Objects: [], TotalRecords: 0 });
    await new WinkClient('http://s/', 'tok', { fetchImpl, locale: 'de' }).list('cameras', { search: 'a b' });
    const [url, init] = fetchImpl.mock.calls[0];
    expect(url).toBe('http://s/api/v1/cameras?search=a+b');
    expect(init.headers).toMatchObject({ Authorization: 'Bearer tok', 'Accept-Language': 'de' });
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

  it('sends times in UTC and builds download links', async () => {
    const fetchImpl = reply(200, {});
    const client = new WinkClient('http://s', 'tok', { fetchImpl });
    const from = new Date('2026-03-08T05:00:00Z');
    await client.startPlayback('cam 1', from);
    await client.deleteVideo('cam_1', from, new Date('2026-03-08T06:00:00Z'));
    await client.startPlayback('cam 1', from, null, undefined, 'low');
    expect(fetchImpl.mock.calls[0][0]).toBe('http://s/api/v1/cameras/cam%201/playback');
    expect(JSON.parse(fetchImpl.mock.calls[0][1].body)).toEqual({ FromUtc: '2026-03-08T05:00:00.000Z', ToUtc: null, Quality: 'high' });
    expect(JSON.parse(fetchImpl.mock.calls[2][1].body).Quality).toBe('low');
    expect(fetchImpl.mock.calls[1][0]).toBe('http://s/api/v1/recordings?cameraId=cam_1&fromUtc=2026-03-08T05%3A00%3A00.000Z&toUtc=2026-03-08T06%3A00%3A00.000Z');
    expect(client.downloadUrl('/media/x/clip.mp4')).toBe('http://s/media/x/clip.mp4?download=true');
    expect(client.downloadUrl({ Url: '/media/x/clip.mp4?a=1' })).toBe('http://s/media/x/clip.mp4?a=1&download=true');
  });

  it('signs in with a password or an access key', async () => {
    const fetchImpl = reply(201, { Token: 't' });
    const client = new WinkClient('http://s', null, { fetchImpl });
    await client.signIn({ email: 'a@b', password: 'x' });
    await client.signIn({ accessKey: 'k', secretKey: 's' });
    expect(fetchImpl.mock.calls.map((c) => JSON.parse(c[1].body))).toEqual([{ Email: 'a@b', Password: 'x' }, { AccessKey: 'k', SecretKey: 's' }]);
  });
});
