// Geometry of the day timeline. Times are milliseconds since 1970.

const MINUTE = 60000;
const HOUR = 60 * MINUTE;
/** Closest zoom: five minutes across the whole width. */
export const MIN_VIEW_MS = 5 * MINUTE;
const STEPS = [MINUTE, 2 * MINUTE, 5 * MINUTE, 10 * MINUTE, 15 * MINUTE, 30 * MINUTE, HOUR, 2 * HOUR, 3 * HOUR, 4 * HOUR, 6 * HOUR, 12 * HOUR];

export const clamp = (value, low, high) => Math.min(high, Math.max(low, value));

/** Keep a view inside the day and not closer than the closest zoom. */
export function fitView(start, length, day) {
  const size = clamp(length, MIN_VIEW_MS, day.to - day.from);
  const from = clamp(start, day.from, day.to - size);
  return { from, to: from + size };
}

/** Zoom by a factor (below 1 is closer) around a moment that stays in place. */
export function zoomView(view, day, factor, around) {
  const size = view.to - view.from;
  const next = clamp(size * factor, MIN_VIEW_MS, day.to - day.from);
  const at = clamp(around, view.from, view.to);
  return fitView(at - ((at - view.from) / size) * next, next, day);
}

/** Move a view so that a moment is inside it. The same object comes back when it already is. */
export function followView(view, day, time) {
  if (time >= view.from && time <= view.to) return view;
  const size = view.to - view.from;
  return fitView(time - size * 0.1, size, day);
}

/** Position of a moment, from 0 to 1 inside the view. */
export const toFraction = (time, view) => (time - view.from) / (view.to - view.from);
export const toTime = (fraction, view) => view.from + clamp(fraction, 0, 1) * (view.to - view.from);

/**
 * Moments for the axis, at most `count`. Steps of an hour or more follow the clock and not the hours passed, so labels stay
 * at 2, 4, 6 on days when the clocks change.
 */
export function ticks(view, count) {
  const size = view.to - view.from;
  const step = STEPS.find((s) => size / s <= Math.max(2, count)) || STEPS[STEPS.length - 1];
  const small = Math.min(step, HOUR);
  const first = new Date(view.from);
  first.setMinutes(0, 0, 0);
  const out = [];
  for (let at = first.getTime(); at <= view.to; at += small) {
    if (at < view.from) continue;
    if (step > HOUR && new Date(at).getHours() % (step / HOUR) !== 0) continue;
    out.push(at);
  }
  return out;
}

/** Order a selection, keep it inside the day, on whole seconds, and at least a second long. */
export function fitRange(start, end, day) {
  const [a, b] = [start, end].map((t) => Math.round(t / 1000) * 1000).sort((x, y) => x - y);
  const from = clamp(a, day.from, day.to - 1000);
  return { from, to: clamp(b, from + 1000, day.to) };
}
