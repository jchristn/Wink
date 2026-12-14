import { describe, expect, it } from 'vitest';
import { eventSpan, rowsByCamera, timelineRange, timelineTicks, timelineWindow } from './eventTimeline';

const HOUR = 3600000;

describe('events timeline', () => {
  it('ends the window now', () => {
    expect(timelineWindow('hour', 10 * HOUR)).toEqual({ from: 9 * HOUR, to: 10 * HOUR });
    expect(timelineRange('nonsense').id).toBe('day');
  });

  it('places events in the window', () => {
    const from = 0;
    const to = 100 * 1000;
    expect(eventSpan({ StartUtc: new Date(10000).toISOString(), EndUtc: new Date(30000).toISOString() }, from, to)).toEqual({ left: 10, width: 20 });
    // Short events stay visible, ongoing ones last until now, and earlier starts are cut at the window.
    expect(eventSpan({ StartUtc: new Date(50000).toISOString(), EndUtc: new Date(50000).toISOString() }, from, to).width).toBe(0.6);
    expect(eventSpan({ StartUtc: new Date(80000).toISOString(), EndUtc: null }, from, to)).toEqual({ left: 80, width: 20 });
    expect(eventSpan({ StartUtc: new Date(-5000).toISOString(), EndUtc: new Date(5000).toISOString() }, from, to)).toEqual({ left: 0, width: 5 });
  });

  it('puts ticks on whole steps', () => {
    const from = new Date(2026, 11, 14, 9, 7).getTime();
    const ticks = timelineTicks(from, from + HOUR, 10 * 60000);
    expect(ticks.map((t) => new Date(t.time).getMinutes())).toEqual([10, 20, 30, 40, 50, 0]);
    const day = timelineTicks(new Date(2026, 11, 14, 1).getTime(), new Date(2026, 11, 15, 1).getTime(), 3 * HOUR);
    expect(day.map((t) => new Date(t.time).getHours())).toEqual([3, 6, 9, 12, 15, 18, 21, 0]);
  });

  it('gives every camera a row', () => {
    const rows = rowsByCamera(
      [
        { Id: 'a', Name: 'Door' },
        { Id: 'b', Name: 'Yard' }
      ],
      [
        { Id: '2', CameraId: 'a', StartUtc: '2026-12-14T10:00:00Z' },
        { Id: '1', CameraId: 'a', StartUtc: '2026-12-14T09:00:00Z' },
        { Id: '3', CameraId: 'gone', StartUtc: '2026-12-14T09:30:00Z' }
      ]
    );
    expect(rows.map((r) => [r.name, r.events.map((e) => e.Id)])).toEqual([
      ['Door', ['1', '2']],
      ['Yard', []],
      ['gone', ['3']]
    ]);
  });
});
