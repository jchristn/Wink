// The recent motion and motion heatmap views, shared by the dashboard and the mobile app. Windows follow the clock of the
// device, so that the columns of a heatmap start at whole local hours (and, for a week, at local midnight and every six
// hours after it).
import type { EventHeatmap, EventHeatmapCell, EventHeatmapQuery } from './types';

export type MotionRangeId = 'hour' | 'day' | 'week';

export interface MotionRange {
  id: MotionRangeId;
  /** Width of one heatmap column. */
  bucketMinutes: number;
  /** Columns in the heatmap. */
  bucketCount: number;
  /** Numbers of columns between time labels that line up with the clock, smallest first. See labelStep. */
  labelSteps: number[];
}

/** Last hour in 12 columns of 5 minutes, last day in 24 of an hour, last week in 28 of 6 hours. */
export const MOTION_RANGES: MotionRange[] = [
  { id: 'hour', bucketMinutes: 5, bucketCount: 12, labelSteps: [1, 2, 3, 6, 12] },
  { id: 'day', bucketMinutes: 60, bucketCount: 24, labelSteps: [1, 2, 3, 4, 6, 12] },
  { id: 'week', bucketMinutes: 360, bucketCount: 28, labelSteps: [1, 2, 4, 8, 12] }
];

/** Steps of colour in the heatmap, not counting the empty step 0. */
export const HEAT_LEVELS = 4;

const MINUTE = 60000;

/** True for the id of a motion range. */
export function isMotionRangeId(value: unknown): value is MotionRangeId {
  return MOTION_RANGES.some((r) => r.id === value);
}

/** A motion range by id. An unknown id gives the last day. */
export function motionRange(id: string | null | undefined): MotionRange {
  return MOTION_RANGES.find((r) => r.id === id) || MOTION_RANGES[1];
}

/**
 * The heatmap window of a range: it ends at the first local bucket boundary after now, and holds the range's number of
 * buckets. A week ends at the next of local 00:00, 06:00, 12:00, or 18:00. When the clocks change inside a week, the
 * columns before the change are an hour off the local six-hour marks, because every column has the same length.
 */
export function heatmapWindow(id: string | null | undefined, now: Date | number = Date.now()): EventHeatmapQuery & { fromUtc: Date; toUtc: Date } {
  const range = motionRange(id);
  const end = new Date(now);
  end.setSeconds(0, 0);
  if (range.bucketMinutes < 60) {
    end.setMinutes(Math.floor(end.getMinutes() / range.bucketMinutes) * range.bucketMinutes + range.bucketMinutes);
  } else {
    const hours = range.bucketMinutes / 60;
    end.setMinutes(0);
    end.setHours(Math.floor(end.getHours() / hours) * hours + hours);
  }
  const from = new Date(end.getTime() - range.bucketCount * range.bucketMinutes * MINUTE);
  return { fromUtc: from, toUtc: end, bucketMinutes: range.bucketMinutes };
}

/** Start of the recent motion list for a range: an hour, a day, or a week before now. */
export function recentStart(id: string | null | undefined, now: Date | number = Date.now()): Date {
  const range = motionRange(id);
  return new Date(new Date(now).getTime() - range.bucketCount * range.bucketMinutes * MINUTE);
}

/**
 * Colour step of a cell: 0 for no motion at all, and 1 to HEAT_LEVELS by the seconds of motion against the busiest cell.
 * A cell with any motion is at least 1, so that a little motion never looks like none. The square root lifts small
 * values, so that one long event does not make every other cell look empty.
 */
export function heatLevel(cell: Pick<EventHeatmapCell, 'Count' | 'MotionSeconds'> | null | undefined, maxSeconds: number, levels: number = HEAT_LEVELS): number {
  if (!cell) return 0;
  const seconds = Math.max(0, Number(cell.MotionSeconds) || 0);
  const count = Math.max(0, Number(cell.Count) || 0);
  if (seconds <= 0 && count <= 0) return 0;
  const max = Number(maxSeconds) || 0;
  if (max <= 0 || seconds <= 0) return 1;
  return Math.min(levels, Math.max(1, Math.ceil(Math.sqrt(Math.min(1, seconds / max)) * levels)));
}

const LABEL_STEPS = [1, 2, 3, 4, 6, 8, 12, 24];

/**
 * Show a time label under every nth column, so that labels of labelWidth pixels do not overlap on columns of
 * columnWidth pixels. The step is the smallest of steps that fits: pass the range's labelSteps so that labels stay on
 * whole hours or days (a week labelled every 3 columns would jump between 00:00, 18:00, and 12:00).
 */
export function labelStep(columnCount: number, columnWidth: number, labelWidth: number, steps: number[] = LABEL_STEPS): number {
  if (!(columnWidth > 0) || !(labelWidth > 0)) return Math.max(1, columnCount);
  for (const step of steps) {
    if (step * columnWidth >= labelWidth) return step;
  }
  return Math.max(1, columnCount);
}

/** True when the column at index gets a label with this step. */
export function isLabelled(index: number, step: number): boolean {
  return step > 0 && index % step === 0;
}

/** Seconds of motion rounded for display: whole seconds, and at least 1 for any motion. */
export function roundSeconds(seconds: number): number {
  const value = Number(seconds) || 0;
  if (value <= 0) return 0;
  return Math.max(1, Math.round(value));
}

/** The time span of a heatmap column, to show the motion in it. Null for an index outside the heatmap. */
export function bucketWindow(heatmap: Pick<EventHeatmap, 'Buckets'> | null | undefined, index: number): { fromUtc: string; toUtc: string } | null {
  const bucket = heatmap && heatmap.Buckets ? heatmap.Buckets[index] : null;
  return bucket ? { fromUtc: bucket.BucketStartUtc, toUtc: bucket.BucketEndUtc } : null;
}

/** True when a time is a valid date, such as a fromUtc taken from an address. */
export function isTime(value: string | null | undefined): value is string {
  return !!value && !Number.isNaN(new Date(value).getTime());
}
