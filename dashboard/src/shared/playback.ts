// Positions in recorded video. A playback playlist joins the recorded pieces and leaves out the gaps between them, so
// player seconds and the time of day differ after the first gap.
import type { CameraEvent, Playback, PlaybackSpan, TimeRange } from './types';

/** Longest playlist that the server makes, in milliseconds. */
export const MAX_PLAYBACK_MS = 2 * 3600 * 1000;

const ms = (value: string | Date | number): number => (typeof value === 'number' ? value : new Date(value).getTime());

/** Length of a playlist in seconds. */
export function playbackLength(spans: PlaybackSpan[]): number {
  return spans.reduce((total, span) => total + span.DurationSeconds, 0);
}

/** Time of day at a player position. Null without video. Positions outside the playlist give its first or last moment. */
export function positionToTime(spans: PlaybackSpan[], seconds: number): Date | null {
  if (!spans.length) return null;
  let left = Math.max(0, seconds);
  for (const span of spans) {
    if (left < span.DurationSeconds) return new Date(ms(span.StartUtc) + left * 1000);
    left -= span.DurationSeconds;
  }
  const last = spans[spans.length - 1];
  return new Date(ms(last.StartUtc) + last.DurationSeconds * 1000);
}

/**
 * Player position, in seconds, of a time of day. A time in a gap gives the start of the next piece. Null when the time is
 * at or after the end of the playlist, so the caller must ask for another one.
 */
export function timeToPosition(spans: PlaybackSpan[], time: string | Date | number): number | null {
  const wanted = ms(time);
  let before = 0;
  for (const span of spans) {
    const start = ms(span.StartUtc);
    if (wanted < start) return before;
    if (wanted < start + span.DurationSeconds * 1000) return before + (wanted - start) / 1000;
    before += span.DurationSeconds;
  }
  return null;
}

/** True when a playlist covers a time, so a player can seek instead of loading another one. */
export function playbackCovers(spans: PlaybackSpan[], time: string | Date | number): boolean {
  return spans.length > 0 && ms(time) >= ms(spans[0].StartUtc) && timeToPosition(spans, time) !== null;
}

/** Sort ranges and join those that touch or are less than `toleranceMs` apart. */
export function mergeRanges(ranges: TimeRange[], toleranceMs = 2000): TimeRange[] {
  const sorted = [...ranges].sort((a, b) => ms(a.StartUtc) - ms(b.StartUtc));
  const out: TimeRange[] = [];
  for (const range of sorted) {
    const last = out[out.length - 1];
    if (last && ms(range.StartUtc) - ms(last.EndUtc) <= toleranceMs) {
      if (ms(range.EndUtc) > ms(last.EndUtc)) last.EndUtc = range.EndUtc;
    } else out.push({ StartUtc: range.StartUtc, EndUtc: range.EndUtc });
  }
  return out;
}

/** The given time when there is video at it, otherwise the start of the next video. Null when nothing follows. */
export function nextVideo(ranges: TimeRange[], time: string | Date | number): Date | null {
  const wanted = ms(time);
  const found = mergeRanges(ranges, 0).find((r) => ms(r.EndUtc) > wanted);
  return found ? new Date(Math.max(wanted, ms(found.StartUtc))) : null;
}

/** Milliseconds of video between two times. */
export function videoWithin(ranges: TimeRange[], from: string | Date | number, to: string | Date | number): number {
  const [start, end] = [ms(from), ms(to)];
  return mergeRanges(ranges, 0).reduce((total, r) => total + Math.max(0, Math.min(end, ms(r.EndUtc)) - Math.max(start, ms(r.StartUtc))), 0);
}

/**
 * Nearest event that starts before (-1) or after (1) a time. Going back ignores an event that started less than
 * `slackMs` ago, so pressing "previous" twice moves on.
 */
export function adjacentEvent(events: CameraEvent[], time: string | Date | number, direction: -1 | 1, slackMs = 3000): CameraEvent | null {
  const now = ms(time);
  const sorted = [...events].sort((a, b) => ms(a.StartUtc) - ms(b.StartUtc));
  if (direction === 1) return sorted.find((e) => ms(e.StartUtc) > now + 500) || null;
  return sorted.reverse().find((e) => ms(e.StartUtc) < now - slackMs) || null;
}

/** The video of an event starts this long before it, to show what led up to it. */
export const EVENT_LEAD_MS = 10000;

/** It runs this long after the event. */
export const EVENT_TAIL_MS = 5000;

/** Longest event that the server makes. An event still going can last this long. */
const EVENT_MAX_MS = 5 * 60 * 1000;

/** The stretch of video to play for an event. */
export function eventRange(event: Pick<CameraEvent, 'StartUtc' | 'EndUtc'>): { from: Date; to: Date } {
  const start = ms(event.StartUtc);
  return { from: new Date(start - EVENT_LEAD_MS), to: new Date((event.EndUtc ? ms(event.EndUtc) : start + EVENT_MAX_MS) + EVENT_TAIL_MS) };
}

/** How long after an event its video may still be on its way, for example while a camera's connection recovers. */
export const VIDEO_PENDING_MS = 5 * 60 * 1000;

/** How often a player asks again for video that has not arrived. */
export const VIDEO_RETRY_MS = 2000;

/**
 * True when an event's video cannot be played yet: the event is still going or ended less than VIDEO_PENDING_MS ago, and
 * the playlist (null when the server had no video at all) does not reach the event. A playlist that grows plays from the
 * start of the event on, and any other one waits for the event's end.
 */
export function videoPending(event: Pick<CameraEvent, 'StartUtc' | 'EndUtc'>, playback: Pick<Playback, 'Spans' | 'Growing'> | null, now: number = Date.now()): boolean {
  if (event.EndUtc && now - ms(event.EndUtc) > VIDEO_PENDING_MS) return false;
  const spans = playback?.Spans ?? [];
  if (spans.length === 0) return true;
  const last = spans[spans.length - 1];
  const needed = playback?.Growing ? event.StartUtc : (event.EndUtc ?? event.StartUtc);
  return ms(last.StartUtc) + last.DurationSeconds * 1000 < ms(needed);
}
