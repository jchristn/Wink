import type { AppStateStatus } from 'react-native';

/** What the app lock does when the app state changes. */
export interface LockTransition {
  lock: boolean;
  /** Ask for the face, finger, or passcode now. */
  prompt: boolean;
  /** Whether the app has been in the background since it last unlocked. */
  wentBackground: boolean;
}

/**
 * Decide what the lock does for an app state change. The system's own sheet moves the app to `inactive` and back to
 * `active`, so only a real trip to the background locks the app, and only the return from it asks again.
 */
export function lockTransition(next: AppStateStatus, locked: boolean, wentBackground: boolean): LockTransition {
  if (next === 'background') return { lock: true, prompt: false, wentBackground: true };
  if (next === 'active' && wentBackground) return { lock: false, prompt: locked, wentBackground: false };
  return { lock: false, prompt: false, wentBackground };
}
