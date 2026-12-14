// Layout of the events timeline, shared by the dashboard and the mobile app: one row per camera, time across, a mark
// where each event was in a window of time.
import type { CameraEvent } from './types';

export type TimelineRangeId = 'hour' | 'day' | 'week';

export interface TimelineRange {
  id: TimelineRangeId;
  /** Length of the window, in milliseconds. */
  ms: number;
  /** Time between tick marks. */
  tickMs: number;
}

export interface TimelineTick {
  time: number;
  /** Distance from the start of the window, in percent. */
  percent: number;
}

export interface TimelineRow {
  id: string;
  name: string;
  events: CameraEvent[];
}

const HOUR = 3600000;

/** Windows the timeline can show, newest at the end. */
export const TIMELINE_RANGES: TimelineRange[] = [
  { id: 'hour', ms: HOUR, tickMs: 10 * 60000 },
  { id: 'day', ms: 24 * HOUR, tickMs: 3 * HOUR },
  { id: 'week', ms: 7 * 24 * HOUR, tickMs: 24 * HOUR }
];

/** The range with this id, or the day. */
export function timelineRange(id: string | null | undefined): TimelineRange {
  return TIMELINE_RANGES.find((r) => r.id === id) || TIMELINE_RANGES[1];
}

/** The window of a range that ends now. */
export function timelineWindow(id: string | null | undefined, now: number = Date.now()): { from: number; to: number } {
  const range = timelineRange(id);
  return { from: now - range.ms, to: now };
}

const time = (value: string | null | undefined): number | null => (value === null || value === undefined ? null : new Date(value).getTime());

/**
 * Where an event sits, as start and width in percent of the time shown; an event without an end lasts until now; a short
 * one still gets a visible width.
 */
export function eventSpan(event: Pick<CameraEvent, 'StartUtc' | 'EndUtc'>, from: number, to: number, minPercent = 0.6): { left: number; width: number } {
  const length = to - from;
  const start = Math.max(from, time(event.StartUtc) ?? from);
  const end = Math.min(to, time(event.EndUtc) ?? to);
  const left = ((start - from) / length) * 100;
  const width = Math.max(minPercent, ((Math.max(end, start) - start) / length) * 100);
  return { left: Math.min(left, 100 - minPercent), width: Math.min(width, 100 - Math.min(left, 100 - minPercent)) };
}

/**
 * Tick marks across the window, on whole local steps (every 10 minutes, 3 hours, or day), as times and percent from the
 * start.
 */
export function timelineTicks(from: number, to: number, tickMs: number): TimelineTick[] {
  const first = new Date(from);
  if (tickMs >= 24 * HOUR) first.setHours(0, 0, 0, 0);
  else if (tickMs >= HOUR) first.setMinutes(0, 0, 0);
  else first.setSeconds(0, 0);
  let at = first.getTime();
  const step = (t: number): number => {
    const d = new Date(t);
    if (tickMs >= 24 * HOUR) d.setDate(d.getDate() + Math.round(tickMs / (24 * HOUR)));
    else d.setTime(d.getTime() + tickMs);
    return d.getTime();
  };
  // Align to the step: 3-hour ticks fall on 0:00, 3:00, 6:00, and 10-minute ticks on :00, :10, :20.
  if (tickMs < 24 * HOUR) {
    const d = new Date(at);
    const unit = tickMs >= HOUR ? d.getHours() * HOUR : d.getMinutes() * 60000;
    at -= unit % tickMs;
  }
  const ticks: TimelineTick[] = [];
  while (at <= to) {
    if (at >= from) ticks.push({ time: at, percent: ((at - from) / (to - from)) * 100 });
    at = step(at);
  }
  return ticks;
}

/** Events by camera, each camera's in time order; cameras without events get an empty row. */
export function rowsByCamera(cameras: { Id: string; Name: string }[], events: CameraEvent[]): TimelineRow[] {
  const rows = new Map<string, TimelineRow>(cameras.map((c) => [c.Id, { id: c.Id, name: c.Name, events: [] }]));
  for (const e of events) {
    let row = rows.get(e.CameraId);
    if (!row) {
      row = { id: e.CameraId, name: e.CameraId, events: [] };
      rows.set(e.CameraId, row);
    }
    row.events.push(e);
  }
  for (const row of rows.values()) row.events.sort((a, b) => (time(a.StartUtc) ?? 0) - (time(b.StartUtc) ?? 0));
  return [...rows.values()];
}
