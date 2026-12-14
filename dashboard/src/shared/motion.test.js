import { afterEach, describe, expect, it, vi } from 'vitest';
import { WinkClient } from './client';
import { HEAT_LEVELS, MOTION_RANGES, bucketWindow, heatLevel, heatmapWindow, isLabelled, isMotionRangeId, isTime, labelStep, motionRange, recentStart, roundSeconds } from './motion';

describe('motion ranges', () => {
  it('has an hour of 5 minutes, a day of hours, and a week of 6 hours', () => {
    expect(MOTION_RANGES.map((r) => [r.id, r.bucketMinutes, r.bucketCount])).toEqual([
      ['hour', 5, 12],
      ['day', 60, 24],
      ['week', 360, 28]
    ]);
    expect(isMotionRangeId('week')).toBe(true);
    expect(isMotionRangeId('month')).toBe(false);
    expect(motionRange('nonsense').id).toBe('day');
  });

  it('ends the hour at the next 5 minutes of the local clock', () => {
    const now = new Date(2026, 4, 6, 14, 7, 31);
    const w = heatmapWindow('hour', now);
    expect(w.toUtc).toEqual(new Date(2026, 4, 6, 14, 10));
    expect(w.fromUtc).toEqual(new Date(2026, 4, 6, 13, 10));
    expect(w.bucketMinutes).toBe(5);
  });

  it('ends the day at the next whole local hour, also when now is on the hour', () => {
    expect(heatmapWindow('day', new Date(2026, 4, 6, 14, 0, 0)).toUtc).toEqual(new Date(2026, 4, 6, 15));
    const w = heatmapWindow('day', new Date(2026, 4, 6, 14, 59, 59));
    expect(w.toUtc).toEqual(new Date(2026, 4, 6, 15));
    expect(w.toUtc.getTime() - w.fromUtc.getTime()).toBe(24 * 3600000);
  });

  it('ends the week at the next local 6 hours, from midnight', () => {
    const w = heatmapWindow('week', new Date(2026, 4, 6, 19, 30));
    expect(w.toUtc).toEqual(new Date(2026, 4, 7, 0));
    expect(w.toUtc.getTime() - w.fromUtc.getTime()).toBe(28 * 6 * 3600000);
    expect(heatmapWindow('week', new Date(2026, 4, 6, 5, 59)).toUtc).toEqual(new Date(2026, 4, 6, 6));
    expect(w.fromUtc.getHours() % 6).toBe(0);
  });

  it('starts the recent list an hour, a day, or a week ago', () => {
    const now = new Date(2026, 4, 6, 14, 7, 31);
    expect(now.getTime() - recentStart('hour', now).getTime()).toBe(3600000);
    expect(now.getTime() - recentStart('day', now).getTime()).toBe(86400000);
    expect(now.getTime() - recentStart('week', now).getTime()).toBe(7 * 86400000);
  });
});

describe('heat levels', () => {
  it('keeps empty cells apart from cells with a little motion', () => {
    expect(heatLevel({ Count: 0, MotionSeconds: 0 }, 100)).toBe(0);
    expect(heatLevel(null, 100)).toBe(0);
    expect(heatLevel({ Count: 0, MotionSeconds: 0.2 }, 1000)).toBe(1);
    expect(heatLevel({ Count: 1, MotionSeconds: 0 }, 100)).toBe(1);
    expect(heatLevel({ Count: 1, MotionSeconds: 5 }, 0)).toBe(1);
  });

  it('reaches the top only at the busiest cell', () => {
    expect(heatLevel({ Count: 1, MotionSeconds: 100 }, 100)).toBe(HEAT_LEVELS);
    expect(heatLevel({ Count: 1, MotionSeconds: 400 }, 100)).toBe(HEAT_LEVELS);
    expect(heatLevel({ Count: 1, MotionSeconds: 30 }, 100)).toBeLessThan(HEAT_LEVELS);
    const levels = [1, 10, 40, 90].map((s) => heatLevel({ Count: 1, MotionSeconds: s }, 100));
    expect([...levels].sort()).toEqual(levels);
  });
});

describe('labels and windows', () => {
  it('thins labels so they do not overlap', () => {
    expect(labelStep(12, 60, 44)).toBe(1);
    expect(labelStep(24, 14, 44)).toBe(4);
    expect(labelStep(28, 20, 44)).toBe(3);
    expect(labelStep(5, 0, 44)).toBe(5);
    expect(labelStep(28, 20, 44, motionRange('week').labelSteps)).toBe(4);
    expect(labelStep(28, 3, 44, motionRange('week').labelSteps)).toBe(28);
    expect([0, 1, 2, 3, 4].filter((i) => isLabelled(i, 2))).toEqual([0, 2, 4]);
  });

  it('rounds seconds and reads the window of a column', () => {
    expect(roundSeconds(0)).toBe(0);
    expect(roundSeconds(0.3)).toBe(1);
    expect(roundSeconds(61.6)).toBe(62);
    const heatmap = { Buckets: [{ BucketStartUtc: 'a', BucketEndUtc: 'b' }] };
    expect(bucketWindow(heatmap, 0)).toEqual({ fromUtc: 'a', toUtc: 'b' });
    expect(bucketWindow(heatmap, 1)).toBeNull();
    expect(isTime('2026-01-02T03:04:05Z')).toBe(true);
    expect(isTime('soon')).toBe(false);
  });
});

describe('client', () => {
  afterEach(() => vi.restoreAllMocks());

  it('asks for the heatmap window as given, and lists only motion', async () => {
    const fetchImpl = vi.fn(async () => ({ ok: true, status: 200, headers: new Headers({ 'content-type': 'application/json' }), json: async () => ({ Objects: [], TotalRecords: 0 }), text: async () => '{}' }));
    const client = new WinkClient('http://127.0.0.1:8800', 'token', { fetchImpl });
    await client.getEventHeatmap({ fromUtc: new Date(Date.UTC(2026, 0, 2, 3, 30)), toUtc: new Date(Date.UTC(2026, 0, 2, 4, 30)), bucketMinutes: 5, cameraId: 'cam_1' });
    const url = new URL(fetchImpl.mock.calls[0][0]);
    expect(url.pathname).toBe('/api/v1/events/heatmap');
    expect(url.searchParams.get('fromUtc')).toBe('2026-01-02T03:30:00.000Z');
    expect(url.searchParams.get('bucketMinutes')).toBe('5');
    expect(url.searchParams.get('cameraId')).toBe('cam_1');
    await client.listMotion({ eventType: 'CameraOffline', cameraId: 'cam_2' });
    const list = new URL(fetchImpl.mock.calls[1][0]);
    expect(list.pathname).toBe('/api/v1/events');
    expect(list.searchParams.get('eventType')).toBe('Motion');
    expect(list.searchParams.get('cameraId')).toBe('cam_2');
  });
});
