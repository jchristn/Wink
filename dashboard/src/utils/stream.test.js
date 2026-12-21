import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { START_LIMIT_MS } from '../shared/recovery';
import { hlsConfig, isAppleMobile, openStream, prefersNative } from './stream';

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

describe('a start position on iPhone', () => {
  const open = async (paused) => {
    const video = new EventTarget();
    Object.assign(video, { paused, currentTime: 0, canPlayType: () => 'maybe', removeAttribute: () => {}, load: () => {} });
    return { video, stream: await openStream(video, '/a.m3u8', { startPosition: 59, onFatal: () => {} }) };
  };

  it('waits until a paused player plays, and goes to the latest moment picked', async () => {
    const { video, stream } = await open(true);
    video.dispatchEvent(new Event('loadedmetadata'));
    expect(video.currentTime).toBe(0);
    expect(stream.position()).toBe(59);
    stream.seek(69);
    expect(video.currentTime).toBe(0);
    video.paused = false;
    video.dispatchEvent(new Event('playing'));
    expect(video.currentTime).toBe(69);
    video.currentTime = 75;
    video.dispatchEvent(new Event('playing'));
    expect(stream.position()).toBe(75);
    stream.seek(20);
    expect(video.currentTime).toBe(20);
    stream.destroy();
  });

  it('applies at once when the player already plays', async () => {
    const { video, stream } = await open(false);
    video.dispatchEvent(new Event('loadedmetadata'));
    expect(video.currentTime).toBe(59);
    stream.destroy();
  });
});

describe('a player that has not started', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('waits for Play as long as it takes, and counts the start limit from then', async () => {
    const video = new EventTarget();
    Object.assign(video, { paused: true, currentTime: 0, canPlayType: () => 'maybe', removeAttribute: () => {}, load: () => {} });
    const onFatal = vi.fn();
    const stream = await openStream(video, '/a.m3u8', { onFatal });
    vi.advanceTimersByTime(START_LIMIT_MS * 3);
    expect(onFatal).not.toHaveBeenCalled();
    video.paused = false;
    vi.advanceTimersByTime(START_LIMIT_MS - 2000);
    expect(onFatal).not.toHaveBeenCalled();
    vi.advanceTimersByTime(5000);
    expect(onFatal).toHaveBeenCalledExactlyOnceWith('start');
    stream.destroy();
  });
});
