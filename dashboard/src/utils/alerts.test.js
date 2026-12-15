import { describe, expect, it } from 'vitest';
import { channelStatus, deliveryReason, describeReason, deviceStatus, householdZone, knownZone, lastFailureReason, inputToMinutes, relayReady, isTopic, minutesToInput, nextMorning, pauseUntil, quietHoursError, randomSecret, randomTopic, sampleWebhookBody } from './alerts';
import { isAllowedUrl, validateSettings } from './settingsSchema';
import { REASON_KEYS, isNotificationReason, reasonText } from '../shared/alertReasons';
import { DYNAMIC } from '../../scripts/check-i18n.mjs';

const DEVICE = { Active: true, InactiveReason: null, PausedUntilUtc: null, LastDeliveredUtc: null, LastFailureUtc: null, LastFailure: null };

describe('quiet hours', () => {
  it('turns minutes into a time field and back', () => {
    expect(minutesToInput(22 * 60)).toBe('22:00');
    expect(minutesToInput(7 * 60 + 5)).toBe('07:05');
    expect(minutesToInput(null)).toBe('');
    expect(inputToMinutes('22:30')).toBe(1350);
    expect(inputToMinutes('')).toBeNull();
    expect(inputToMinutes('25:00')).toBeNull();
  });

  it('needs both times or neither, and two different ones', () => {
    expect(quietHoursError('', '')).toBeNull();
    expect(quietHoursError('22:00', '07:00')).toBeNull();
    expect(quietHoursError('22:00', '')).toBe('alerts.phones.quietBoth');
    expect(quietHoursError('', '07:00')).toBe('alerts.phones.quietBoth');
    expect(quietHoursError('07:00', '07:00')).toBe('alerts.phones.quietSame');
  });
});

describe('pauses', () => {
  const now = new Date(2026, 11, 14, 22, 30);

  it('pauses for an hour, eight hours, or until the next 07:00 in this browser', () => {
    expect(pauseUntil('none', '2030-01-01T00:00:00Z', now)).toBeNull();
    expect(pauseUntil('keep', '2030-01-01T00:00:00Z', now)).toBe('2030-01-01T00:00:00Z');
    expect(new Date(pauseUntil('1h', null, now)).getTime() - now.getTime()).toBe(3600000);
    expect(new Date(pauseUntil('8h', null, now)).getTime() - now.getTime()).toBe(8 * 3600000);
    const morning = new Date(pauseUntil('morning', null, now));
    expect([morning.getDate(), morning.getHours(), morning.getMinutes()]).toEqual([15, 7, 0]);
  });

  it('pauses until this morning when it is still night', () => {
    const early = nextMorning(new Date(2026, 11, 15, 2, 0));
    expect([early.getDate(), early.getHours()]).toEqual([15, 7]);
  });
});

describe('status', () => {
  it('puts an expired token before a failure, a failure before a pause, and a pause before receiving', () => {
    expect(deviceStatus({ ...DEVICE, Active: false, InactiveReason: 'TokenExpired' }).state).toBe('expired');
    expect(deviceStatus({ ...DEVICE, Active: false, InactiveReason: 'SignedOut' }).state).toBe('inactive');
    const failing = { ...DEVICE, LastDeliveredUtc: '2026-12-14T01:00:00Z', LastFailureUtc: '2026-12-14T02:00:00Z', PausedUntilUtc: '2999-01-01T00:00:00Z' };
    expect(deviceStatus(failing)).toEqual({ state: 'failing', tone: 'danger' });
    expect(deviceStatus({ ...failing, LastDeliveredUtc: '2026-12-14T03:00:00Z' }).state).toBe('paused');
    expect(deviceStatus({ ...DEVICE, PausedUntilUtc: '2000-01-01T00:00:00Z' }).state).toBe('receiving');
    expect(channelStatus({ ...DEVICE, Active: false }).state).toBe('off');
    expect(channelStatus({ ...DEVICE, LastFailureUtc: '2026-12-14T02:00:00Z' }).state).toBe('failing');
  });

  it('says when a phone cannot get alerts because of the relay, and says nothing of the relay when its status is not known', () => {
    const atRelay = { ...DEVICE, RelayRegistered: true };
    const ready = { Enabled: true, Registered: true };
    expect(relayReady(ready)).toBe(true);
    expect(relayReady({ Enabled: true, Registered: false })).toBe(false);
    expect(relayReady(null)).toBe(false);
    expect(deviceStatus(atRelay, Date.now(), ready).state).toBe('receiving');
    expect(deviceStatus(atRelay, Date.now(), { Enabled: false, Registered: true })).toEqual({ state: 'relayOff', tone: 'warning' });
    expect(deviceStatus(atRelay, Date.now(), { Enabled: true, Registered: false })).toEqual({ state: 'notAtRelay', tone: 'warning' });
    expect(deviceStatus({ ...atRelay, RelayRegistered: false }, Date.now(), ready).state).toBe('notAtRelay');
    expect(deviceStatus({ ...atRelay, Active: false, InactiveReason: 'TokenExpired' }, Date.now(), { Enabled: false }).state).toBe('expired');
    expect(deviceStatus({ ...atRelay, RelayRegistered: false }).state).toBe('receiving');
  });
});

describe('made-up values', () => {
  it('makes topics ntfy accepts and secrets of 32 bytes', () => {
    const topic = randomTopic();
    expect(isTopic(topic)).toBe(true);
    expect(topic).not.toBe(randomTopic());
    expect(randomSecret()).toMatch(/^[0-9a-f]{64}$/);
    expect(isTopic('has space')).toBe(false);
  });
});

describe('alert settings', () => {
  it('wants an https relay and an http or https public address', () => {
    expect(isAllowedUrl('https://relay.usewink.net', 'https')).toBe(true);
    expect(isAllowedUrl('http://relay.usewink.net', 'https')).toBe(false);
    expect(isAllowedUrl('http://127.0.0.1:9000', 'https')).toBe(true);
    expect(isAllowedUrl('http://192.168.1.4:8801', 'http')).toBe(true);
    expect(isAllowedUrl('ftp://nope', 'http')).toBe(false);
    const settings = { Analysis: { Enable: false }, Database: { Type: 'Sqlite' }, Notifications: { Enable: true, CooldownSeconds: 120, DeliveryRetentionDays: 30, SendTimeoutMs: 10000, MaxAttempts: 3, SnapshotWaitSeconds: 5, WebhookLinkMinutes: 60, PublicUrl: 'wink.local', Relay: { Url: 'http://relay.usewink.net' } } };
    const errors = validateSettings(settings);
    expect(errors['Notifications.PublicUrl']).toBe('settings.errors.url');
    expect(errors['Notifications.Relay.Url']).toBe('settings.errors.httpsUrl');
  });
});

describe('webhook sample', () => {
  it('shows every field the server sends, in the order of REST_API.md', () => {
    const body = JSON.parse(sampleWebhookBody('Driveway'));
    expect(Object.keys(body)).toEqual(['EventId', 'EventType', 'CameraId', 'CameraName', 'StartUtc', 'Title', 'Body', 'DashboardUrl', 'SnapshotUrl']);
    expect(body.Body).toBe('Motion at Driveway');
  });
});

describe('reasons', () => {
  const t = (key, values = {}) => key + JSON.stringify(values);

  it('turns a reason into a text key with its values', () => {
    const fmt = (d) => d.toISOString();
    expect(reasonText('Paused', '2026-12-15T00:40:55Z', null, fmt)).toEqual({ key: 'Paused', values: { time: '2026-12-15T00:40:55.000Z' } });
    expect(reasonText('QuietHours', null, null, fmt)).toBeNull();
    expect(reasonText('HttpStatus', null, 503, fmt)).toEqual({ key: 'HttpStatus', values: { status: 503 } });
    expect(reasonText('HttpStatus', null, null, fmt)).toEqual({ key: 'HttpError', values: {} });
    expect(reasonText('RelayOff', null, null, fmt)).toEqual({ key: 'RelayOff', values: {} });
    expect(reasonText('FromTheFuture', null, null, fmt)).toBeNull();
    expect(reasonText(null, null, null, fmt)).toBeNull();
    expect(isNotificationReason('TokenExpired')).toBe(true);
    expect(isNotificationReason('tokenexpired')).toBe(false);
  });

  it('has a catalog key for every reason', () => {
    expect([...DYNAMIC['alerts.reasons']].sort()).toEqual([...REASON_KEYS].sort());
  });

  it('formats the end of a pause in the household time zone, and falls back to the English detail', () => {
    const paused = { Reason: 'Paused', ReasonUntilUtc: '2026-12-15T00:40:55Z', StatusCode: null, Error: 'Paused until 2026-12-15 00:40:55Z.' };
    expect(deliveryReason(t, 'en', paused, 'Asia/Tokyo')).toMatch(/^alerts\.reasons\.Paused\{"time":"12\/15\/26, 9:40\sAM"\}$/);
    expect(deliveryReason(t, 'en', paused, 'UTC')).toMatch(/^alerts\.reasons\.Paused\{"time":"12\/15\/26, 12:40\sAM"\}$/);
    expect(deliveryReason(t, 'en', { ...paused, Reason: 'Unheard' }, 'UTC')).toBe('Paused until 2026-12-15 00:40:55Z.');
    expect(deliveryReason(t, 'en', { ...paused, Reason: null, Error: null }, 'UTC')).toBe('');
    expect(deliveryReason(t, 'en', null, 'UTC')).toBe('');
    expect(describeReason(t, 'en', { reason: 'Timeout', error: 'No answer within 10000 ms.' })).toBe('alerts.reasons.Timeout{}');
    expect(lastFailureReason(t, 'en', { LastFailureReason: 'HttpStatus', LastFailure: 'HTTP 401' })).toBe('alerts.reasons.HttpError{}');
    expect(lastFailureReason(t, 'en', { LastFailureReason: null, LastFailure: 'boom' })).toBe('boom');
  });

  it('only uses a time zone this browser knows', () => {
    expect(knownZone('Asia/Tokyo')).toBe('Asia/Tokyo');
    expect(knownZone('Not/AZone')).toBeUndefined();
    expect(knownZone(null)).toBeUndefined();
    expect(householdZone({ Settings: { Cameras: { TimeZone: 'Europe/Berlin' } } })).toBe('Europe/Berlin');
    expect(householdZone(null)).toBeUndefined();
  });
});
