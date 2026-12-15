import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { addDays, clockTime, dayKey, dayRange, isDayKey, timeOnDay } from './localDay';
import { adjacentEvent, eventRange, mergeRanges, nextVideo, playbackCovers, playbackLength, positionToTime, timeToPosition, videoPending, videoWithin } from './playback';

const T = (clock) => '2026-05-01T' + clock + 'Z';
const iso = (d) => (d ? d.toISOString().slice(11, 19) : null);

describe('playback positions', () => {
  // A minute from 10:00, a gap, then two minutes from 10:05.
  const spans = [
    { StartUtc: T('10:00:00'), DurationSeconds: 60 },
    { StartUtc: T('10:05:00'), DurationSeconds: 120 }
  ];

  it('turns player seconds into the time of day across a gap', () => {
    expect(playbackLength(spans)).toBe(180);
    expect([0, 59, 60, 179, 999, -5].map((s) => iso(positionToTime(spans, s)))).toEqual(['10:00:00', '10:00:59', '10:05:00', '10:06:59', '10:07:00', '10:00:00']);
    expect(positionToTime([], 3)).toBeNull();
  });

  it('turns a time of day into player seconds and skips gaps', () => {
    expect([T('09:00:00'), T('10:00:30'), T('10:03:00'), T('10:05:10'), T('10:07:00')].map((t) => timeToPosition(spans, t))).toEqual([0, 30, 60, 70, null]);
  });

  it('gives back the same time for every second of video', () => {
    for (let s = 0; s < 180; s += 7) expect(timeToPosition(spans, positionToTime(spans, s))).toBeCloseTo(s, 3);
  });

  it('knows when a seek needs another playlist', () => {
    expect(playbackCovers(spans, T('10:03:00'))).toBe(true);
    expect(playbackCovers(spans, T('09:59:59'))).toBe(false);
    expect(playbackCovers(spans, T('10:07:00'))).toBe(false);
    expect(playbackCovers([], T('10:03:00'))).toBe(false);
  });
});

describe('ranges of video', () => {
  const ranges = [
    { StartUtc: T('10:05:00'), EndUtc: T('10:06:00') },
    { StartUtc: T('10:00:00'), EndUtc: T('10:01:00') },
    { StartUtc: T('10:01:01'), EndUtc: T('10:02:00') }
  ];

  it('joins pieces that follow each other', () => {
    expect(mergeRanges(ranges).map((r) => r.StartUtc.slice(11, 19) + ' ' + r.EndUtc.slice(11, 19))).toEqual(['10:00:00 10:02:00', '10:05:00 10:06:00']);
    expect(ranges).toHaveLength(3);
  });

  it('finds the next video and measures a selection', () => {
    expect(iso(nextVideo(ranges, T('10:00:30')))).toBe('10:00:30');
    expect(iso(nextVideo(ranges, T('10:03:00')))).toBe('10:05:00');
    expect(nextVideo(ranges, T('10:06:00'))).toBeNull();
    expect(videoWithin(ranges, T('10:00:30'), T('10:05:30'))).toBe((30 + 59 + 30) * 1000);
    expect(videoWithin(ranges, T('10:03:00'), T('10:04:00'))).toBe(0);
  });

  it('steps through events', () => {
    const events = ['10:03:00', '10:01:00', '10:02:00'].map((t) => ({ Id: t, StartUtc: T(t) }));
    expect(adjacentEvent(events, T('10:01:00'), 1).Id).toBe('10:02:00');
    expect(adjacentEvent(events, T('10:02:01'), -1).Id).toBe('10:01:00');
    expect(adjacentEvent(events, T('10:02:30'), -1).Id).toBe('10:02:00');
    expect(adjacentEvent(events, T('10:03:00'), 1)).toBeNull();
    expect(adjacentEvent([], T('10:03:00'), -1)).toBeNull();
  });
});

describe('days in local time', () => {
  const before = process.env.TZ;
  beforeAll(() => {
    process.env.TZ = 'America/New_York';
  });
  afterAll(() => {
    if (before === undefined) delete process.env.TZ;
    else process.env.TZ = before;
  });

  const hours = (key) => (dayRange(key).to - dayRange(key).from) / 3600000;

  it('covers short, long, and normal days exactly', () => {
    expect(dayRange('2026-03-08').from.toISOString()).toBe('2026-03-08T05:00:00.000Z');
    expect(hours('2026-03-08')).toBe(23);
    expect(hours('2026-11-01')).toBe(25);
    expect(hours('2026-06-01')).toBe(24);
    expect(dayRange('2026-03-08').to).toEqual(dayRange('2026-03-09').from);
  });

  it('steps over months, years, and clock changes', () => {
    expect(addDays('2026-03-07', 1)).toBe('2026-03-08');
    expect(addDays('2026-11-02', -1)).toBe('2026-11-01');
    expect(addDays('2026-01-01', -1)).toBe('2025-12-31');
    expect(addDays('2028-02-28', 1)).toBe('2028-02-29');
    expect(dayKey('2026-03-08T04:59:59Z')).toBe('2026-03-07');
  });

  it('reads clock times on a day', () => {
    expect(timeOnDay('2026-06-01', '14:05').toISOString()).toBe('2026-06-01T18:05:00.000Z');
    expect(timeOnDay('2026-03-08', '02:30').toISOString()).toBe('2026-03-08T07:30:00.000Z');
    expect(clockTime('2026-06-01T18:05:09Z')).toBe('14:05:09');
    expect([timeOnDay('2026-06-01', '24:00'), timeOnDay('2026-06-01', 'noon'), timeOnDay('2026-02-30', '10:00')]).toEqual([null, null, null]);
    expect(isDayKey('2026-02-30')).toBe(false);
    expect(isDayKey('2026-02-28')).toBe(true);
  });
});

describe('video of an event', () => {
  const at = (s) => new Date(Date.UTC(2026, 11, 15, 3, 22, s)).toISOString();
  const event = { StartUtc: at(39), EndUtc: at(43) };
  const going = { StartUtc: at(39), EndUtc: null };
  const now = Date.UTC(2026, 11, 15, 3, 22, 50);
  const video = (start, seconds, Growing) => ({ Spans: [{ StartUtc: at(start), DurationSeconds: seconds }], Growing });
  it('starts 10 seconds before the event, and runs past the end or the longest event', () => {
    expect(eventRange(event)).toEqual({ from: new Date(at(29)), to: new Date(at(48)) });
    expect(eventRange(going)).toEqual({ from: new Date(at(29)), to: new Date(at(39 + 305)) });
  });
  it('waits for the end of the event when the playlist does not grow', () => {
    expect(videoPending(event, null, now)).toBe(true);
    expect(videoPending(event, video(-18, 60), now)).toBe(true);
    expect(videoPending(event, video(17, 60), now)).toBe(false);
  });
  it('plays a growing playlist from the start of the event on', () => {
    expect(videoPending(event, video(-25, 60, true), now)).toBe(true);
    expect(videoPending(event, video(-18, 60, true), now)).toBe(false);
    expect(videoPending(going, video(-18, 60, true), now)).toBe(false);
  });
  it('stops waiting a few minutes after the event, but not while it is still going', () => {
    expect(videoPending(event, null, now + 6 * 60 * 1000)).toBe(false);
    expect(videoPending(going, null, now + 60 * 60 * 1000)).toBe(true);
  });
});
