// Helpers for the Alerts pages: quiet hours, pauses, the status of a phone, why an alert did not arrive, and the values a
// channel form makes up.
import { reasonText } from '../shared/alertReasons';
import { formatDateTime } from '../i18n/formatters';

export const PLATFORMS = ['Ios', 'Android'];
export const OUTCOMES = ['Delivered', 'Failed', 'Gone', 'RateLimited', 'Skipped'];
export const CHANNEL_TYPES = ['Ntfy', 'Webhook'];
export const NTFY_SERVER = 'https://ntfy.sh';
export const OUTCOME_TONES = { Delivered: 'success', Failed: 'danger', Gone: 'warning', RateLimited: 'warning', Skipped: 'neutral' };
/** The hour that "until morning" pauses until, in the browser's time zone. */
export const MORNING_HOUR = 7;

/** "HH:MM" for minutes after midnight, or '' for none. */
export function minutesToInput(minutes) {
  if (minutes === null || minutes === undefined || !Number.isFinite(Number(minutes))) return '';
  const m = Math.max(0, Math.min(1439, Math.trunc(Number(minutes))));
  return String(Math.floor(m / 60)).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0');
}

/** Minutes after midnight for "HH:MM", or null for an empty or unreadable value. */
export function inputToMinutes(value) {
  const match = /^(\d{1,2}):(\d{2})/.exec(String(value || ''));
  if (!match) return null;
  const h = Number(match[1]);
  const m = Number(match[2]);
  if (h > 23 || m > 59) return null;
  return h * 60 + m;
}

/** Quiet hours need a start and an end, or neither. Returns an i18n key for the problem, or null. */
export function quietHoursError(start, end) {
  const a = inputToMinutes(start);
  const b = inputToMinutes(end);
  if (a === null && b === null) return null;
  if (a === null || b === null) return 'alerts.phones.quietBoth';
  if (a === b) return 'alerts.phones.quietSame';
  return null;
}

/** A moment at a clock time, for formatting minutes after midnight with formatTime and timeZone UTC. */
export function clockDate(minutes) {
  return new Date(Date.UTC(2000, 0, 1, Math.floor(minutes / 60), minutes % 60));
}

/** The next 07:00 in the browser's time zone after `now`. */
export function nextMorning(now = new Date()) {
  const morning = new Date(now.getFullYear(), now.getMonth(), now.getDate(), MORNING_HOUR, 0, 0, 0);
  if (morning.getTime() <= now.getTime()) morning.setDate(morning.getDate() + 1);
  return morning;
}

/** PausedUntilUtc for a pause choice: 'none', '1h', '8h', 'morning', or 'keep' to leave the current pause. */
export function pauseUntil(choice, current = null, now = new Date()) {
  switch (choice) {
    case 'keep':
      return current;
    case '1h':
      return new Date(now.getTime() + 3600000).toISOString();
    case '8h':
      return new Date(now.getTime() + 8 * 3600000).toISOString();
    case 'morning':
      return nextMorning(now).toISOString();
    default:
      return null;
  }
}

/** A time zone this browser can format in, such as America/Los_Angeles, or undefined for the browser's own. */
export function knownZone(zone) {
  if (!zone || typeof zone !== 'string') return undefined;
  try {
    new Intl.DateTimeFormat('en', { timeZone: zone });
    return zone;
  } catch {
    return undefined;
  }
}

/** The household time zone from the settings response, or undefined when it is not set or not known here. */
export function householdZone(settings) {
  return knownZone(settings && settings.Settings && settings.Settings.Cameras && settings.Settings.Cameras.TimeZone);
}

/**
 * Why an alert did not arrive, in this language: `reason` and `untilUtc` as the server sent them, with the end of a pause
 * or of quiet hours in the household time zone `zone`. Falls back to `error`, the English detail, for a reason this
 * dashboard does not know, and to '' when there is neither.
 */
export function describeReason(t, locale, { reason, untilUtc = null, statusCode = null, error = null }, zone) {
  const text = reasonText(reason, untilUtc, statusCode, (d) => formatDateTime(d, locale, { dateStyle: 'short', timeStyle: 'short', timeZone: knownZone(zone) }));
  if (text) return t('alerts.reasons.' + text.key, text.values);
  return error || '';
}

/** Why a delivery did not arrive. */
export function deliveryReason(t, locale, delivery, zone) {
  if (!delivery) return '';
  return describeReason(t, locale, { reason: delivery.Reason, untilUtc: delivery.ReasonUntilUtc, statusCode: delivery.StatusCode, error: delivery.Error }, zone);
}

/** Why the last alert to a phone or channel failed. */
export function lastFailureReason(t, locale, target) {
  if (!target) return '';
  return describeReason(t, locale, { reason: target.LastFailureReason, error: target.LastFailure });
}

/** True when a pause is still running. */
export function isPaused(pausedUntilUtc, now = Date.now()) {
  return !!pausedUntilUtc && new Date(pausedUntilUtc).getTime() > now;
}

/** True when the last alert to a target failed and nothing has been delivered since. */
export function isFailing(target) {
  if (!target || !target.LastFailureUtc) return false;
  return !target.LastDeliveredUtc || new Date(target.LastFailureUtc).getTime() >= new Date(target.LastDeliveredUtc).getTime();
}

/** True when the relay is on and this server is registered with it, so phones can get alerts. */
export function relayReady(relay) {
  return !!relay && !!relay.Enabled && !!relay.Registered;
}

/**
 * How a phone is doing, in the order that matters most: no longer usable, cut off from the relay, failing, paused, or
 * receiving. `relay` is the relay status, or null when it is not known. Returns { state, tone } with state one of
 * expired, inactive, relayOff, notAtRelay, failing, paused, receiving.
 */
export function deviceStatus(device, now = Date.now(), relay = null) {
  if (!device.Active) return device.InactiveReason === 'TokenExpired' ? { state: 'expired', tone: 'danger' } : { state: 'inactive', tone: 'neutral' };
  if (relay && !relay.Enabled) return { state: 'relayOff', tone: 'warning' };
  if (relay && (!relay.Registered || !device.RelayRegistered)) return { state: 'notAtRelay', tone: 'warning' };
  if (isFailing(device)) return { state: 'failing', tone: 'danger' };
  if (isPaused(device.PausedUntilUtc, now)) return { state: 'paused', tone: 'warning' };
  return { state: 'receiving', tone: 'success' };
}

/** The same for a channel, which has no pause and no token: off, failing, or working. */
export function channelStatus(channel) {
  if (!channel.Active) return { state: 'off', tone: 'neutral' };
  if (isFailing(channel)) return { state: 'failing', tone: 'danger' };
  return { state: 'working', tone: 'success' };
}

function randomBytes(count) {
  const bytes = new Uint8Array(count);
  globalThis.crypto.getRandomValues(bytes);
  return bytes;
}

/** A topic that is hard to guess, because anyone who knows an ntfy.sh topic can read it. */
export function randomTopic() {
  const letters = 'abcdefghijkmnpqrstuvwxyz23456789';
  return 'wink-' + Array.from(randomBytes(20), (b) => letters[b % letters.length]).join('');
}

/** A webhook signing secret: 32 random bytes as hex. */
export function randomSecret() {
  return Array.from(randomBytes(32), (b) => b.toString(16).padStart(2, '0')).join('');
}

/** ntfy topics are letters, digits, underscores, and hyphens, up to 64 of them. */
export function isTopic(value) {
  return /^[A-Za-z0-9_-]{1,64}$/.test(String(value || ''));
}

export function isHttpUrl(value) {
  try {
    const url = new URL(String(value || '').trim());
    return (url.protocol === 'http:' || url.protocol === 'https:') && !!url.hostname;
  } catch {
    return false;
  }
}

/**
 * What a webhook receives, as an example, with every field the server sends. The camera name is passed in so that it
 * reads naturally in every language. Title and Body are in English, as the server writes them for webhooks.
 */
export function sampleWebhookBody(cameraName) {
  return JSON.stringify(
    {
      EventId: 'evt_2f7KqB1xY9',
      EventType: 'Motion',
      CameraId: 'cam_8dHw3LmQ0a',
      CameraName: cameraName,
      StartUtc: '2026-12-14T02:14:07.512Z',
      Title: cameraName,
      Body: 'Motion at ' + cameraName,
      DashboardUrl: 'https://wink.example.net/dashboard/events?event=evt_2f7KqB1xY9',
      SnapshotUrl: 'https://wink.example.net/api/v1/media/snapshot?ticket=...'
    },
    null,
    2
  );
}

/**
 * How a receiver checks X-Wink-Signature: HMAC-SHA256, as hex, of the X-Wink-Timestamp header, a period, and the raw body.
 * It also refuses an old timestamp, so a recorded request cannot be sent again later, as REST_API.md does.
 */
export const SIGNATURE_SAMPLE = [
  'import hashlib, hmac, time',
  '',
  'def is_from_wink(secret: str, headers, body: bytes, max_age: int = 300) -> bool:',
  '    timestamp = headers.get("X-Wink-Timestamp", "")',
  '    signature = headers.get("X-Wink-Signature", "")',
  '    if not timestamp.isdigit() or abs(time.time() - int(timestamp)) > max_age:',
  '        return False',
  '    signed = timestamp.encode() + b"." + body',
  '    expected = hmac.new(secret.encode(), signed, hashlib.sha256).hexdigest()',
  '    return hmac.compare_digest(expected, signature)'
].join('\n');
