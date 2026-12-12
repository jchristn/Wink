import { expect, it } from 'vitest';
import { defaultServerUrl } from './serverUrl';

it('offers the address the dashboard was opened on', () => {
  expect(defaultServerUrl({ protocol: 'http:', host: '192.168.1.10:8801' })).toBe('http://192.168.1.10:8801');
  expect(defaultServerUrl({ protocol: 'https:', host: 'wink.example.com' })).toBe('https://wink.example.com');
  expect(defaultServerUrl({ protocol: 'file:', host: '' })).toBe('http://127.0.0.1:8800');
});
