import type { TFunction } from 'i18next';
import { addDays, dayKey } from '@dashboard/shared/localDay';

type Moment = string | number | Date;

/**
 * Keep a piece of text, such as a camera name, in its own direction inside a sentence of the other direction.
 * Without it, "Front door, 12/12/2026 3:15 PM" is reordered on an Arabic screen.
 */
export function isolate(text: string): string {
  return '\u2068' + text + '\u2069';
}

/** Pieces of different directions joined by commas, each kept in its own direction. */
export function joinIsolated(parts: (string | null | undefined)[]): string {
  return parts.filter((p): p is string => !!p).map(isolate).join(', ');
}

/** Date and time in the app language. */
export function formatDateTime(value: Moment, locale: string): string {
  return new Date(value).toLocaleString(locale, { dateStyle: 'medium', timeStyle: 'short' });
}

/** Clock time, with seconds unless `seconds` is false. */
export function formatTime(value: Moment, locale: string, seconds = true): string {
  return new Date(value).toLocaleTimeString(locale, { hour: 'numeric', minute: '2-digit', second: seconds ? '2-digit' : undefined });
}

/** A calendar day such as 2026-03-08: Today, Yesterday, or the weekday and date. */
export function formatDay(key: string, t: TFunction, locale: string, now: Moment = Date.now()): string {
  const today = dayKey(now);
  if (key === today) return t('mobile.day.today');
  if (key === addDays(today, -1)) return t('mobile.day.yesterday');
  const [y, m, d] = key.split('-').map(Number);
  return new Date(y, m - 1, d, 12).toLocaleDateString(locale, { weekday: 'short', month: 'short', day: 'numeric' });
}

/** Length as 2:05, or 1:02:05 from one hour on. */
export function formatLength(ms: number): string {
  const total = Math.max(0, Math.round(ms / 1000));
  const [h, m, s] = [Math.floor(total / 3600), Math.floor((total % 3600) / 60), total % 60];
  return (h ? h + ':' + String(m).padStart(2, '0') : String(m)) + ':' + String(s).padStart(2, '0');
}

const UNITS = ['B', 'KB', 'MB', 'GB', 'TB'];

/** Size with one decimal at most, such as 1.4 GB. */
export function formatBytes(bytes: number, locale: string): string {
  let value = Math.max(0, bytes);
  let unit = 0;
  while (value >= 1000 && unit < UNITS.length - 1) {
    value /= 1000;
    unit += 1;
  }
  return value.toLocaleString(locale, { maximumFractionDigits: value < 10 && unit > 0 ? 1 : 0 }) + ' ' + UNITS[unit];
}
