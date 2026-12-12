// Layout of the timeline: the day runs along a strip, and the moment under the fixed marker is the one that plays.
import type { CameraEvent, TimeRange } from '@dashboard/shared/types';
import { mergeRanges } from '@dashboard/shared/playback';

export const MINUTE = 60000;
export const HOUR = 60 * MINUTE;

/** Hours that fit across the screen at each zoom step, widest first. */
export const ZOOMS = [24, 6, 1, 1 / 6];
export const DEFAULT_ZOOM = 1;

/** Minutes between labelled ticks at each zoom step, which leaves room for a label such as "10:30 AM". */
const LABEL_MINUTES = [360, 120, 15, 5];
const TICK_MINUTES = [60, 30, 5, 1];

export interface Tick {
  time: number;
  labelled: boolean;
}

/** Ticks between two moments. They fall on round clock times, also on the days when the clocks change. */
export function ticksBetween(from: number, to: number, zoom: number): Tick[] {
  const step = TICK_MINUTES[zoom];
  const start = new Date(from);
  start.setMinutes(0, 0, 0);
  if (step >= 60) start.setHours(0);
  const out: Tick[] = [];
  for (let time = start.getTime(); time <= to; time += step * MINUTE) {
    if (time < from) continue;
    const d = new Date(time);
    out.push({ time, labelled: (d.getHours() * 60 + d.getMinutes()) % LABEL_MINUTES[zoom] === 0 });
  }
  return out;
}

export interface Bar {
  key: string;
  left: number;
  width: number;
}

const ms = (value: string) => new Date(value).getTime();

/** Bars for the ranges that touch a window, in pixels from the start of the day. Gaps under a pixel are closed. */
export function barsFor(ranges: TimeRange[], day: { from: number; to: number }, window: { from: number; to: number }, pxPerMs: number): Bar[] {
  return mergeRanges(ranges, Math.max(2000, 1 / pxPerMs))
    .map((r) => ({ start: Math.max(ms(r.StartUtc), day.from), end: Math.min(ms(r.EndUtc), day.to) }))
    .filter((r) => r.end > r.start && r.end >= window.from && r.start <= window.to)
    .map((r) => ({ key: String(r.start), left: (r.start - day.from) * pxPerMs, width: Math.max(2, (r.end - r.start) * pxPerMs) }));
}

/** Bars for events that touch a window. An event that goes on, or is very short, is still wide enough to see. */
export function eventBars(events: CameraEvent[], day: { from: number; to: number }, window: { from: number; to: number }, pxPerMs: number, now: number): (Bar & { event: CameraEvent })[] {
  return events
    .map((event) => ({ event, start: ms(event.StartUtc), end: event.EndUtc ? ms(event.EndUtc) : event.EventType === 'Motion' ? now : ms(event.StartUtc) }))
    .filter((e) => e.end >= window.from && e.start <= window.to)
    .map((e) => {
      const start = Math.max(e.start, day.from);
      return { key: e.event.Id, event: e.event, left: (start - day.from) * pxPerMs, width: Math.max(4, (Math.min(e.end, day.to) - start) * pxPerMs) };
    });
}
