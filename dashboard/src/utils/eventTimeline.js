// Layout of the events timeline: one row per camera, time across, a mark where each event was.

const HOUR = 3600000;

/** Windows the timeline can show, newest at the end. */
export const TIMELINE_RANGES = [
  { id: 'hour', ms: HOUR, tickMs: 10 * 60000 },
  { id: 'day', ms: 24 * HOUR, tickMs: 3 * HOUR },
  { id: 'week', ms: 7 * 24 * HOUR, tickMs: 24 * HOUR }
];

/** The range with this id, or the day. */
export function timelineRange(id) {
  return TIMELINE_RANGES.find((r) => r.id === id) || TIMELINE_RANGES[1];
}

/** The window of a range that ends now. */
export function timelineWindow(id, now = Date.now()) {
  const range = timelineRange(id);
  return { from: now - range.ms, to: now };
}

const time = (value) => (value === null || value === undefined ? null : new Date(value).getTime());

/**
 * Where an event sits, as start and width in percent of the window. An event without an end lasts until now; a short
 * one still gets a visible width.
 */
export function eventSpan(event, from, to, minPercent = 0.6) {
  const length = to - from;
  const start = Math.max(from, time(event.StartUtc));
  const end = Math.min(to, time(event.EndUtc) ?? to);
  const left = ((start - from) / length) * 100;
  const width = Math.max(minPercent, ((Math.max(end, start) - start) / length) * 100);
  return { left: Math.min(left, 100 - minPercent), width: Math.min(width, 100 - Math.min(left, 100 - minPercent)) };
}

/**
 * Tick marks across the window, on whole local steps (every 10 minutes, 3 hours, or day), as times and percent from the
 * start.
 */
export function timelineTicks(from, to, tickMs) {
  const first = new Date(from);
  if (tickMs >= 24 * HOUR) first.setHours(0, 0, 0, 0);
  else if (tickMs >= HOUR) first.setMinutes(0, 0, 0);
  else first.setSeconds(0, 0);
  let at = first.getTime();
  const step = (t) => {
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
  const ticks = [];
  while (at <= to) {
    if (at >= from) ticks.push({ time: at, percent: ((at - from) / (to - from)) * 100 });
    at = step(at);
  }
  return ticks;
}

/** Events by camera, each camera's in time order; cameras without events get an empty row. */
export function rowsByCamera(cameras, events) {
  const rows = new Map(cameras.map((c) => [c.Id, { id: c.Id, name: c.Name, events: [] }]));
  for (const e of events) {
    if (!rows.has(e.CameraId)) rows.set(e.CameraId, { id: e.CameraId, name: e.CameraName || e.CameraId, events: [] });
    rows.get(e.CameraId).events.push(e);
  }
  for (const row of rows.values()) row.events.sort((a, b) => time(a.StartUtc) - time(b.StartUtc));
  return [...rows.values()];
}
