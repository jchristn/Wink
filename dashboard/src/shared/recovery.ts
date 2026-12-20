// How players recover from a slow or broken connection: how long to wait between attempts, and when a player that should be
// playing has stopped moving. Used by the dashboard and by the mobile app.

/** Waits between attempts, in milliseconds. After the last one, every attempt waits as long as the last. */
const RETRY_STEPS_MS = [1000, 2000, 4000, 8000, 15000];

/** Delay before attempt number `attempt`, counted from 0. */
export function retryDelay(attempt: number): number {
  const index = Math.max(0, Math.min(Math.floor(attempt), RETRY_STEPS_MS.length - 1));
  return RETRY_STEPS_MS[index];
}

/** A live player that has not moved for this long is stuck. */
export const STALL_LIVE_MS = 8000;

/** A player of recorded video that has not moved for this long is stuck. Its pieces are larger than live ones. */
export const STALL_RECORDED_MS = 12000;

/** A player that has not started this long after it was given a link is stuck. */
export const START_LIMIT_MS = 30000;

/** How many times a player of recorded video asks for a new link before the person is told. */
export const MAX_RELINKS = 4;

/** A page or app hidden longer than this reconnects its live video when it comes back, because the server stops idle streams. */
export const LIVE_RESUME_AFTER_MS = 20000;

/**
 * Notices a player that wants to play but does not move. Call `check` regularly with the position and whether the player
 * should be moving. It returns true once the position has stood still for the limit, and then waits a full limit again.
 */
export class StallWatch {
  private readonly limitMs: number;
  private lastPosition = -1;
  private lastMoveMs = 0;
  private wanting = false;

  constructor(limitMs: number) {
    this.limitMs = limitMs;
  }

  /** Start counting again, for example after a seek. */
  reset(now: number): void {
    this.lastPosition = -1;
    this.lastMoveMs = now;
  }

  /** True when the player should be moving and has not moved for the limit. */
  check(position: number, wanting: boolean, now: number): boolean {
    const started = wanting && !this.wanting;
    this.wanting = wanting;
    if (!wanting || started || position !== this.lastPosition) {
      this.lastPosition = position;
      this.lastMoveMs = now;
      return false;
    }
    if (now - this.lastMoveMs < this.limitMs) return false;
    this.lastMoveMs = now;
    return true;
  }
}
