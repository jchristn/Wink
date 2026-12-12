import { expect, it } from 'vitest';
import { dashboardUrl } from './dashboardUrl';

it('uses the address the dashboard was opened on', () => {
  expect(dashboardUrl({ protocol: 'http:', host: '192.168.1.10:8801' })).toBe('http://192.168.1.10:8801');
  expect(dashboardUrl({ protocol: 'https:', host: 'wink.example.com' })).toBe('https://wink.example.com');
  expect(dashboardUrl({ protocol: 'file:', host: '' })).toBe('http://127.0.0.1:8800');
});
