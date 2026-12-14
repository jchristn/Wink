// Auto-refresh choices shared by the dashboard and the app. 0 is None.

/** The seconds a page can refresh every, in the order they are offered. 0 means None. */
export const AUTO_REFRESH_SECONDS: readonly number[] = [0, 15, 30, 60, 120, 180, 300];

/**
 * The page a path belongs to, so one choice covers, for example, every camera's page. Parts that look like a record id
 * (letters and digits with an underscore, or a long run of letters and digits with a digit in it) become ":id".
 */
export function pageKeyOf(path: string): string {
  return path
    .split('?')[0]
    .split('/')
    .filter(Boolean)
    .map((part) => (/^[a-z]+_[A-Za-z0-9_]+$/.test(part) || (part.length >= 12 && /\d/.test(part)) ? ':id' : part))
    .join('/');
}
