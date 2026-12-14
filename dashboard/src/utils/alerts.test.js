import { describe, expect, it } from 'vitest';
import { channelStatus, deviceStatus, inputToMinutes, isTopic, minutesToInput, nextMorning, pauseUntil, quietHoursError, randomSecret, randomTopic } from './alerts';
import { isAllowedUrl, validateSettings } from './settingsSchema';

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
