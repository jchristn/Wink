import type { TFunction } from 'i18next';
import type { MotionRangeId } from '@dashboard/shared/motion';
import type { Palette } from '@/theme/palette';

/** Seconds of motion, short: seconds up to two minutes, then minutes up to two hours, then hours with one decimal. */
export function formatMotionTime(seconds: number, t: TFunction, locale: string): string {
  const value = Math.max(0, Number(seconds) || 0);
  if (value < 120) return t('mobile.motion.seconds', { value: Math.round(value).toLocaleString(locale) });
  if (value < 7200) return t('mobile.motion.minutes', { value: Math.round(value / 60).toLocaleString(locale) });
  return t('mobile.motion.hours', { value: (Math.round(value / 360) / 10).toLocaleString(locale) });
}

/**
 * True when a heatmap column gets a label: its place among the columns since local midnight is a multiple of the step,
 * so that labels fall on round clock times (and on midnight for a week) whatever column the window starts with.
 */
export function isColumnLabelled(start: string | Date, bucketMinutes: number, step: number): boolean {
  const d = new Date(start);
  const ordinal = Math.round((d.getHours() * 60 + d.getMinutes()) / Math.max(1, bucketMinutes));
  return step > 0 && ordinal % step === 0;
}

/** Label under a heatmap column: the clock time, or for a week the weekday at local midnight. */
export function columnLabel(start: string | Date, range: MotionRangeId, locale: string): string {
  const d = new Date(start);
  if (range === 'week' && d.getHours() === 0) return d.toLocaleDateString(locale, { weekday: 'short' });
  if (range === 'week') return d.toLocaleTimeString(locale, { hour: 'numeric' });
  return d.toLocaleTimeString(locale, { hour: 'numeric', minute: '2-digit' });
}

/** Score of an event, 0 to 1, as a whole percentage. */
export function formatScore(score: number, locale: string): string {
  const value = Math.min(1, Math.max(0, Number(score) || 0));
  return Math.round(value * 100).toLocaleString(locale) + '%';
}

/** Opacity of the theme's primary colour for each heat level. Level 0 is drawn as an outlined empty cell instead. */
export const HEAT_OPACITY = [0, 0.3, 0.5, 0.75, 1];

/** Fill and outline of a heatmap cell. Empty cells are the background with a border, so that they differ from low ones. */
export function heatStyle(level: number, colors: Palette): { backgroundColor: string; borderColor: string; opacity: number } {
  if (level <= 0) return { backgroundColor: colors.background, borderColor: colors.border, opacity: 1 };
  return { backgroundColor: colors.primary, borderColor: colors.primary, opacity: HEAT_OPACITY[Math.min(level, HEAT_OPACITY.length - 1)] };
}
