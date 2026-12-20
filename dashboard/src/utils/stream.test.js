import { describe, expect, it } from 'vitest';
import { hlsConfig, isAppleMobile, prefersNative } from './stream';

const iphone = { userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile Safari/604.1', platform: 'iPhone', maxTouchPoints: 5 };
const ipad = { userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.0 Safari/605.1.15', platform: 'MacIntel', maxTouchPoints: 5 };
const mac = { ...ipad, maxTouchPoints: 0 };
const android = { userAgent: 'Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36', platform: 'Linux armv81', maxTouchPoints: 5 };
const element = (answer) => ({ canPlayType: () => answer });

describe('choosing the player', () => {
  it('knows iPhones and iPads, also an iPad that calls itself a Mac', () => {
    expect([iphone, ipad, mac, android].map((nav) => isAppleMobile(nav))).toEqual([true, true, false, false]);
  });

  it("uses Apple's player on iPhone and iPad, hls.js elsewhere, and the browser's own without hls.js", () => {
    expect(prefersNative(element('maybe'), true, iphone)).toBe(true);
    expect(prefersNative(element('maybe'), true, ipad)).toBe(true);
    expect(prefersNative(element('maybe'), true, mac)).toBe(false);
    expect(prefersNative(element('maybe'), true, android)).toBe(false);
    expect(prefersNative(element(''), false, android)).toBe(true);
  });
});

describe('hls.js settings', () => {
  it('stays further from live and retries with growing waits', () => {
    const live = hlsConfig(true);
    expect(live.liveSyncDurationCount).toBe(3);
    expect(live.fragLoadPolicy.default.errorRetry.maxNumRetry).toBeGreaterThanOrEqual(6);
    expect(live.startPosition).toBeUndefined();
  });

  it('starts recorded video at the position asked for', () => {
    expect(hlsConfig(false, 42).startPosition).toBe(42);
  });
});
