// Route metadata drives the navigation. Labels are i18n keys.
export const REPOSITORY_URL = 'https://github.com/jchristn/Wink';
export const DISCORD_URL = 'https://discord.gg/tRAN8HgvK5';
export const APP_VERSION = '0.1.0';

export const NAV_GROUPS = [
  {
    id: 'cameras',
    labelKey: null,
    items: [
      { id: 'home', path: '/dashboard/home', icon: 'home', labelKey: 'nav.home' },
      { id: 'live', path: '/dashboard/live', icon: 'play', labelKey: 'nav.live' },
      { id: 'footage', path: '/dashboard/footage', icon: 'history', labelKey: 'nav.footage' },
      { id: 'clips', path: '/dashboard/clips', icon: 'film', labelKey: 'nav.clips' },
      { id: 'events', path: '/dashboard/events', icon: 'activity', labelKey: 'nav.events' },
      { id: 'cameras', path: '/dashboard/cameras', icon: 'video', labelKey: 'nav.cameras' }
    ]
  },
  {
    id: 'setup',
    labelKey: 'nav.groups.setup',
    items: [
      { id: 'ai', path: '/dashboard/ai', icon: 'sparkle', labelKey: 'nav.ai' },
      { id: 'settings', path: '/dashboard/settings', icon: 'settings', labelKey: 'nav.settings' },
      { id: 'server', path: '/dashboard/server', icon: 'server', labelKey: 'nav.server' }
    ]
  },
  {
    id: 'people',
    labelKey: 'nav.groups.people',
    items: [
      { id: 'users', path: '/dashboard/users', icon: 'users', labelKey: 'nav.users' },
      { id: 'credentials', path: '/dashboard/credentials', icon: 'key', labelKey: 'nav.credentials' },
      { id: 'sessions', path: '/dashboard/sessions', icon: 'clock', labelKey: 'nav.sessions' }
    ]
  },
  {
    id: 'advanced',
    labelKey: 'nav.groups.advanced',
    items: [
      { id: 'audit', path: '/dashboard/audit', icon: 'lock', labelKey: 'nav.audit' },
      { id: 'request-history', path: '/dashboard/request-history', icon: 'endpoints', labelKey: 'nav.requestHistory' },
      { id: 'api-explorer', path: '/dashboard/api-explorer', icon: 'explorer', labelKey: 'nav.apiExplorer' }
    ]
  }
];

/** Address of the footage page for a camera, at a moment when one is given. */
export function footagePath(cameraId, time = null) {
  const query = new URLSearchParams({ camera: cameraId });
  if (time) query.set('at', new Date(time).toISOString());
  return '/dashboard/footage?' + query;
}

export function cameraPath(cameraId) {
  return '/dashboard/cameras/' + encodeURIComponent(cameraId);
}
