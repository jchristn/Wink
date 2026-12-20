import { describe, expect, it } from 'vitest';
import { StallWatch, retryDelay } from './recovery';

describe('retry delays', () => {
  it('grows and then stays at the longest wait', () => {
    expect([0, 1, 2, 3, 4, 5, 50].map(retryDelay)).toEqual([1000, 2000, 4000, 8000, 15000, 15000, 15000]);
    expect(retryDelay(-3)).toBe(1000);
  });
});

describe('stall watch', () => {
  it('fires when a player that should move stands still for the limit, then waits a full limit again', () => {
    const watch = new StallWatch(8000);
    watch.reset(0);
    expect(watch.check(5, true, 1000)).toBe(false);
    expect(watch.check(5, true, 8999)).toBe(false);
    expect(watch.check(5, true, 9000)).toBe(true);
    expect(watch.check(5, true, 10000)).toBe(false);
    expect(watch.check(5, true, 17000)).toBe(true);
  });

  it('does not fire while the player moves or is paused', () => {
    const watch = new StallWatch(8000);
    watch.reset(0);
    for (let t = 1000; t < 60000; t += 1000) expect(watch.check(t / 1000, true, t)).toBe(false);
    for (let t = 60000; t < 120000; t += 1000) expect(watch.check(42, false, t)).toBe(false);
    // Playing again starts the count from then.
    expect(watch.check(42, true, 121000)).toBe(false);
    expect(watch.check(42, true, 128000)).toBe(false);
    expect(watch.check(42, true, 129000)).toBe(true);
  });
});
