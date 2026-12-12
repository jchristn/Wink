import { describe, expect, it } from 'vitest';
import { RANGES, isoToLocalInput, localInputToIso, normalizeBuckets, normalizeEventBuckets, rangeToParams } from './ranges';

const NOW = Date.parse('2026-12-12T10:07:30Z');

describe('chart ranges', () => {
  it('cover a whole number of buckets and end after now', () => {
    for (const r of RANGES) {
      const p = rangeToParams(r.id, NOW);
      expect((Date.parse(p.toUtc) - Date.parse(p.fromUtc)) / 60000, r.id).toBe(r.bucketMinutes * r.bucketCount);
      expect(Date.parse(p.toUtc)).toBeGreaterThanOrEqual(NOW);
    }
  });

  it('fill empty buckets and keep counts in their own bucket', () => {
    const p = rangeToParams('hour', NOW);
    const second = new Date(Date.parse(p.fromUtc) + 60000).toISOString();
    const out = normalizeBuckets({ Buckets: [{ BucketStartUtc: second, SuccessCount: 3, FailureCount: 1 }] }, p, 60);
    expect(out).toHaveLength(60);
    expect(out[1]).toMatchObject({ success: 3, failure: 1 });
    expect(out.reduce((n, b) => n + b.success, 0)).toBe(3);
    expect(normalizeEventBuckets({ Buckets: [{ BucketStartUtc: second, MotionCount: 2, StatusCount: 4 }] }, p, 60)[1]).toMatchObject({ success: 2, failure: 4 });
    expect(normalizeBuckets(null, p, 60)).toHaveLength(60);
  });

  it('round trip local date inputs', () => {
    const iso = '2026-12-12T10:07:00.000Z';
    expect(localInputToIso(isoToLocalInput(iso))).toBe(iso);
    expect(isoToLocalInput('nonsense')).toBe('');
  });
});
