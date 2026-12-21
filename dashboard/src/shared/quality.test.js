import { describe, expect, it } from 'vitest';
import { AutoQuality, isVideoQuality, streamQuality } from './quality';

const MIN = 60000;

describe('video quality', () => {
  it('uses the pick, or what Auto learned', () => {
    const auto = new AutoQuality();
    expect([streamQuality('high', auto), streamQuality('low', auto), streamQuality('auto', auto)]).toEqual(['high', 'low', 'high']);
    auto.stall(7000, 0);
    expect(streamQuality('auto', auto)).toBe('low');
    expect(streamQuality('high', auto)).toBe('high');
    expect([isVideoQuality('auto'), isVideoQuality('medium'), isVideoQuality(null)]).toEqual([true, false, false]);
  });

  it('ignores short waits, and drops to low after two waits within a minute or one long one', () => {
    const auto = new AutoQuality();
    expect(auto.stall(1500, 0)).toBe(false);
    expect(auto.stall(3000, 1000)).toBe(false);
    expect(auto.stall(3000, 2 * MIN)).toBe(false);
    expect(auto.stall(3000, 2 * MIN + 30000)).toBe(true);
    expect(auto.quality).toBe('low');

    const other = new AutoQuality();
    expect(other.stall(6000, 0)).toBe(true);
  });

  it('tries high again after three minutes without trouble, and waits longer when high fails again soon', () => {
    const auto = new AutoQuality();
    auto.stall(9000, 0);
    expect(auto.recover(2 * MIN)).toBe(false);
    // A wait on low pushes the next try back.
    auto.stall(3000, 2 * MIN);
    expect(auto.recover(4 * MIN)).toBe(false);
    expect(auto.recover(5 * MIN)).toBe(true);
    expect(auto.quality).toBe('high');
    expect(auto.stall(8000, 5 * MIN + 10000)).toBe(true);
    expect(auto.recover(5 * MIN + 10000 + 4 * MIN)).toBe(false);
    expect(auto.recover(5 * MIN + 10000 + 6 * MIN)).toBe(true);
  });

  it('starts low when the device says the connection is slow', () => {
    const fast = new AutoQuality();
    fast.hint(false, '4g', 0);
    expect(fast.quality).toBe('high');
    const slow = new AutoQuality();
    slow.hint(false, '3g', 0);
    expect(slow.quality).toBe('low');
    const saver = new AutoQuality();
    saver.hint(true, undefined, 0);
    expect(saver.quality).toBe('low');
  });
});
