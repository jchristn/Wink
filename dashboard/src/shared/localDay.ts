// Calendar days in the time zone of the device. A day is written as 2026-03-08, and it has 23 or 25 hours when the clocks
// change.

const pad = (n: number): string => String(n).padStart(2, '0');

/** The calendar day of a moment, such as 2026-03-08. */
export function dayKey(time: Date | string | number): string {
  const d = new Date(time);
  return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate());
}

/** True for a real calendar day written as 2026-03-08. */
export function isDayKey(value: string | null | undefined): value is string {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value || '');
  return !!m && dayKey(new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 12)) === value;
}

/** A day before or after another. */
export function addDays(key: string, days: number): string {
  const [y, m, d] = key.split('-').map(Number);
  return dayKey(new Date(y, m - 1, d + days, 12));
}

/** First moment of a day and first moment of the next one. */
export function dayRange(key: string): { from: Date; to: Date } {
  const [y, m, d] = key.split('-').map(Number);
  return { from: new Date(y, m - 1, d), to: new Date(y, m - 1, d + 1) };
}

/**
 * Moment of a clock time, such as 14:05 or 14:05:30, on a day. Null when it is not a clock time. A time that the clocks
 * skip moves forward, and a time that happens twice means the first one.
 */
export function timeOnDay(key: string, clock: string): Date | null {
  const t = /^(\d{1,2}):(\d{2})(?::(\d{2}))?$/.exec(clock.trim());
  if (!t || !isDayKey(key) || Number(t[1]) > 23 || Number(t[2]) > 59 || Number(t[3] || 0) > 59) return null;
  const [y, m, d] = key.split('-').map(Number);
  return new Date(y, m - 1, d, Number(t[1]), Number(t[2]), Number(t[3] || 0));
}

/** Clock time of a moment as 14:05:30, the form that time inputs use. */
export function clockTime(time: Date | string | number): string {
  const d = new Date(time);
  return pad(d.getHours()) + ':' + pad(d.getMinutes()) + ':' + pad(d.getSeconds());
}
