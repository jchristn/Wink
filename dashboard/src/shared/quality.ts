// Which stream a player asks for: the camera's main stream (high) or its smaller one (low). The person picks Auto, High, or
// Low. Auto starts high and drops to low when video keeps stopping to wait, then tries high again after a while. Used by
// the dashboard and by the mobile app.

/** What the person picks. */
export type VideoQuality = 'auto' | 'high' | 'low';

/** What a player asks the server for. */
export type StreamQuality = 'high' | 'low';

/** The picks, in the order they are shown. */
export const VIDEO_QUALITIES: VideoQuality[] = ['auto', 'high', 'low'];

/** A wait for video shorter than this is normal, and does not count. */
export const STALL_COUNT_MS = 2000;

/** One wait this long drops Auto to low at once. */
export const LONG_STALL_MS = 6000;

/** Two counted waits this close together drop Auto to low. */
const STALL_WINDOW_MS = 60000;

/** How long Auto plays low before it tries high again. It doubles each time high fails again soon, up to the maximum. */
const UP_AFTER_MS = 3 * 60000;
const MAX_UP_AFTER_MS = 30 * 60000;

/** True for a value that is one of the picks. */
export function isVideoQuality(value: unknown): value is VideoQuality {
  return value === 'auto' || value === 'high' || value === 'low';
}

/**
 * Auto's memory of the connection. One is shared by every player of the app, so what one player learns, the next starts
 * with: on a slow phone network, the next video starts low too.
 */
export class AutoQuality {
  quality: StreamQuality = 'high';
  private stalls: number[] = [];
  private lowSince = 0;
  private upAfter = UP_AFTER_MS;
  private triedHighAt = 0;

  /**
   * Start low when the device says the connection is slow or data is to be saved. `effectiveType` is the browser's guess,
   * such as "3g".
   */
  hint(saveData: boolean | undefined, effectiveType: string | undefined, now: number): void {
    if (saveData || effectiveType === 'slow-2g' || effectiveType === '2g' || effectiveType === '3g') this.drop(now);
  }

  /** Video waited `ms` while it should have played. Returns true when Auto drops to low, so the player must switch. */
  stall(ms: number, now: number): boolean {
    if (ms < STALL_COUNT_MS) return false;
    if (this.quality === 'low') {
      // Still slow: no reason to try high soon.
      this.lowSince = now;
      return false;
    }
    this.stalls = this.stalls.filter((t) => now - t < STALL_WINDOW_MS);
    this.stalls.push(now);
    if (ms < LONG_STALL_MS && this.stalls.length < 2) return false;
    // High failed soon after it was tried again: wait longer before the next try.
    if (this.triedHighAt && now - this.triedHighAt < 2 * STALL_WINDOW_MS) this.upAfter = Math.min(this.upAfter * 2, MAX_UP_AFTER_MS);
    this.drop(now);
    return true;
  }

  /** Call regularly while video plays well. Returns true when Auto goes back to high, so the player must switch. */
  recover(now: number): boolean {
    if (this.quality === 'high' || now - this.lowSince < this.upAfter) return false;
    this.quality = 'high';
    this.triedHighAt = now;
    this.stalls = [];
    return true;
  }

  private drop(now: number): void {
    this.quality = 'low';
    this.lowSince = now;
    this.stalls = [];
  }
}

/** The Auto of this app. */
export const autoQuality = new AutoQuality();

/** The stream to ask for. */
export function streamQuality(choice: VideoQuality, auto: AutoQuality = autoQuality): StreamQuality {
  return choice === 'auto' ? auto.quality : choice;
}
