import { expect, it } from 'vitest';
import { atDetectedAddress, makeAndModel, sortCameras } from './cameras';

it('names a camera by maker and model without repeating the maker', () => {
  expect(makeAndModel({ Manufacturer: 'Reolink', Model: 'RLC-810A' })).toBe('Reolink RLC-810A');
  expect(makeAndModel({ Manufacturer: 'Axis', Model: 'AXIS P3245' })).toBe('AXIS P3245');
  expect(makeAndModel({ Manufacturer: null, Model: null })).toBe('');
});

it('puts cameras that need someone first', () => {
  const list = [{ Name: 'b', Status: 'Online' }, { Name: 'a', Status: 'Online' }, { Name: 'z', IsNew: true }, { Name: 'y', Status: 'Offline' }];
  expect(sortCameras(list).map((c) => c.Name)).toEqual(['z', 'y', 'a', 'b']);
});

it('moves a camera and its streams to the new address, and leaves streams on other hosts alone', () => {
  const camera = { Hostname: '192.168.1.20', DetectedHostname: '192.168.1.31', MainStreamUrl: 'rtsp://192.168.1.20:554/a', SubStreamUrl: 'rtsp://10.0.0.9/b' };
  expect(atDetectedAddress(camera)).toMatchObject({ Hostname: '192.168.1.31', MainStreamUrl: 'rtsp://192.168.1.31:554/a', SubStreamUrl: 'rtsp://10.0.0.9/b' });
  expect(atDetectedAddress({ ...camera, MainStreamUrl: null, SubStreamUrl: null }).MainStreamUrl).toBeNull();
});
