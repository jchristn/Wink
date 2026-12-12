import { DEFAULT_SERVER_URL } from '../shared/client';

/**
 * Address for every API call, video, and download: the one the dashboard was opened on. Its web server passes them on to the
 * Wink server, so nothing in the dashboard needs the server's own port, also behind a reverse proxy.
 */
export function dashboardUrl(location = window.location) {
  if (!/^https?:$/.test(location.protocol) || !location.host) return DEFAULT_SERVER_URL;
  return location.protocol + '//' + location.host;
}
