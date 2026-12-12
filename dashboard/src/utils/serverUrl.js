import { DEFAULT_SERVER_URL } from '../shared/client';

/**
 * Address to offer when none was saved. The web server of the dashboard passes API calls on to the Wink server, so the
 * address the dashboard was opened on is always right, also behind a reverse proxy or on another port.
 */
export function defaultServerUrl(location = window.location) {
  if (!/^https?:$/.test(location.protocol) || !location.host) return DEFAULT_SERVER_URL;
  return location.protocol + '//' + location.host;
}
