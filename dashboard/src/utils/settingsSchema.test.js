import { describe, expect, it } from 'vitest';
import { normalizeForSave, validateSettings } from './settingsSchema';

const base = () => ({ Recording: {}, Clips: {}, Media: {}, Discovery: { Subnets: [] }, Analysis: {}, Logging: {}, Database: {} });

describe('settings form', () => {
  it('checks and tidies camera networks', () => {
    const settings = { ...base(), Discovery: { Subnets: ['192.168.1.0/24 ', '', 'home'] } };
    expect(validateSettings(settings)['Discovery.Subnets']).toBe('discovery.badNetwork');
    settings.Discovery.Subnets.pop();
    expect(validateSettings(settings)).not.toHaveProperty('Discovery.Subnets');
    expect(normalizeForSave(settings).Discovery.Subnets).toEqual(['192.168.1.0/24']);
  });

  it('needs a connection only while AI descriptions are on', () => {
    const key = 'Analysis.ConnectionId';
    expect(validateSettings({ ...base(), Analysis: { Enable: false, ConnectionId: null } })).not.toHaveProperty([key]);
    expect(validateSettings({ ...base(), Analysis: { Enable: true, ConnectionId: null } })[key]).toBe('settings.errors.required');
  });

  it('keeps retention inside the range of the server', () => {
    const saved = normalizeForSave({ ...base(), Recording: { RetentionHours: '0' }, Clips: { RetentionDays: '0', MaxMinutes: '5000' } });
    expect(saved.Recording.RetentionHours).toBe(1);
    expect(saved.Clips).toEqual({ RetentionDays: 0, MaxMinutes: 720 });
  });
});

describe('settings sections', () => {
  it('does not show the relay keys, which the server gets when it registers', async () => {
    const { SETTINGS_SECTIONS } = await import('./settingsSections');
    const paths = SETTINGS_SECTIONS.flatMap((s) => s.fields.map((f) => f.path));
    expect(paths).toContain('Notifications.Relay.Url');
    expect(paths.filter((p) => /^Notifications\.Relay\.(AccessKey|SecretKey)$/.test(p))).toEqual([]);
  });
});
