// Why an alert was skipped or failed, as a text key and its values. Shared by the dashboard and the app, which keep the
// texts in their own catalogs: the dashboard under alerts.reasons, the app under mobile.alerts.reasons.

import type { NotificationReason } from './types';

/** Every reason the server sends, in the order of the server's NotificationReasonEnum. */
export const NOTIFICATION_REASONS: readonly NotificationReason[] = [
  'Paused',
  'QuietHours',
  'RelayOff',
  'RelayNotRegistered',
  'SenderUnavailable',
  'TokenUnreadable',
  'TokenExpired',
  'RelayUnknownPhone',
  'RelayRegistrationFailed',
  'RelayRefused',
  'RelayUnreachable',
  'RelayNoAnswer',
  'RateLimited',
  'HttpStatus',
  'Timeout',
  'Unreachable',
  'NoTopic',
  'NotSent',
  'Unexpected'
];

/** HttpStatus without a status code, as a phone's or channel's last failure has. */
export const HTTP_ERROR_KEY = 'HttpError';

/** Every key a catalog needs: one per reason, and one for an HTTP error without its code. */
export const REASON_KEYS: readonly string[] = [...NOTIFICATION_REASONS, HTTP_ERROR_KEY];

/** A reason ready to translate: the key under the catalog's reasons, and the values the text takes. */
export interface ReasonText {
  key: string;
  values: Record<string, string | number>;
}

/** True for a reason this code knows. A newer server may send one it does not. */
export function isNotificationReason(value: unknown): value is NotificationReason {
  return typeof value === 'string' && (NOTIFICATION_REASONS as readonly string[]).includes(value);
}

/**
 * The text for a reason, or null when there is no reason, it is not known, or a time it needs is missing. The caller
 * then shows the English Error. `formatTime` turns the end of a pause or of quiet hours into text, in the household
 * time zone where the caller knows it.
 */
export function reasonText(
  reason: string | null | undefined,
  untilUtc: string | null | undefined,
  statusCode: number | null | undefined,
  formatTime: (value: Date) => string
): ReasonText | null {
  if (!isNotificationReason(reason)) return null;
  if (reason === 'Paused' || reason === 'QuietHours') {
    const until = untilUtc ? new Date(untilUtc) : null;
    if (!until || Number.isNaN(until.getTime())) return null;
    return { key: reason, values: { time: formatTime(until) } };
  }

  if (reason === 'HttpStatus') {
    if (typeof statusCode === 'number' && statusCode > 0) return { key: reason, values: { status: statusCode } };
    return { key: HTTP_ERROR_KEY, values: {} };
  }

  return { key: reason, values: {} };
}
