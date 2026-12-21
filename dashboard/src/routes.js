// Route metadata drives the navigation. Labels are i18n keys.
export const REPOSITORY_URL = 'https://github.com/jchristn/Wink';
export const DISCORD_URL = 'https://discord.gg/tRAN8HgvK5';
export const APP_VERSION = '0.3.0';

// The sidebar shows a few workspaces. A workspace with more than one tab shows them as a tab strip above the page.
// Each tab keeps its own address, so links and bookmarks to /dashboard/clips and the like still work, and the
// sidebar item opens the first tab. `match` lists further addresses that belong to a tab (a camera's own page).
export const NAV_GROUPS = [
  {
    id: 'main',
    labelKey: null,
    items: [
      { id: 'home', icon: 'home', labelKey: 'nav.home', tabs: [{ id: 'home', path: '/dashboard/home', labelKey: 'nav.home' }] },
      { id: 'live', icon: 'play', labelKey: 'nav.live', tabs: [{ id: 'live', path: '/dashboard/live', labelKey: 'nav.live' }] },
      {
        id: 'footage',
        icon: 'history',
        labelKey: 'nav.footage',
        tabs: [
          { id: 'timeline', path: '/dashboard/timeline', labelKey: 'nav.timeline' },
          { id: 'events', path: '/dashboard/events', labelKey: 'nav.events' },
          { id: 'footage', path: '/dashboard/footage', labelKey: 'nav.recordings' },
          { id: 'clips', path: '/dashboard/clips', labelKey: 'nav.clips' }
        ]
      },
      { id: 'cameras', icon: 'video', labelKey: 'nav.cameras', tabs: [{ id: 'cameras', path: '/dashboard/cameras', labelKey: 'nav.cameras', match: ['/dashboard/cameras/'] }] }
    ]
  },
  {
    id: 'setup',
    labelKey: 'nav.groups.setup',
    items: [
      {
        id: 'settings',
        icon: 'settings',
        labelKey: 'nav.settings',
        tabs: [
          { id: 'settings', path: '/dashboard/settings', labelKey: 'nav.general' },
          { id: 'ai', path: '/dashboard/ai', labelKey: 'nav.ai' },
          { id: 'server', path: '/dashboard/server', labelKey: 'nav.server' }
        ]
      },
      {
        id: 'alerts',
        icon: 'bell',
        labelKey: 'nav.alerts',
        tabs: [
          { id: 'alerts', path: '/dashboard/alerts', labelKey: 'nav.phones' },
          { id: 'alert-channels', path: '/dashboard/alerts/channels', labelKey: 'nav.otherWays' },
          { id: 'alert-history', path: '/dashboard/alerts/history', labelKey: 'nav.recentAlerts' }
        ]
      },
      {
        id: 'people',
        icon: 'users',
        labelKey: 'nav.groups.people',
        tabs: [
          { id: 'users', path: '/dashboard/users', labelKey: 'nav.users' },
          { id: 'credentials', path: '/dashboard/credentials', labelKey: 'nav.credentials' },
          { id: 'sessions', path: '/dashboard/sessions', labelKey: 'nav.sessions' }
        ]
      },
      {
        id: 'advanced',
        icon: 'explorer',
        labelKey: 'nav.groups.advanced',
        tabs: [
          { id: 'audit', path: '/dashboard/audit', labelKey: 'nav.audit' },
          { id: 'request-history', path: '/dashboard/request-history', labelKey: 'nav.requestHistory' },
          { id: 'api-explorer', path: '/dashboard/api-explorer', labelKey: 'nav.apiExplorer' }
        ]
      }
    ]
  }
];

function tabMatches(tab, pathname) {
  return pathname === tab.path || (tab.match || []).some((prefix) => pathname.startsWith(prefix));
}

/** The sidebar item and tab that an address belongs to, or null for an address outside the navigation. */
export function findWorkspace(pathname) {
  for (const group of NAV_GROUPS) {
    for (const item of group.items) {
      const tab = item.tabs.find((candidate) => tabMatches(candidate, pathname));
      if (tab) return { item, tab };
    }
  }
  return null;
}

/** Address of the footage page for a camera, at a moment when one is given, opened for an event when one is given. */
export function footagePath(cameraId, time = null, eventId = null) {
  const query = new URLSearchParams({ camera: cameraId });
  if (time) query.set('at', new Date(time).toISOString());
  if (eventId) query.set('event', eventId);
  return '/dashboard/footage?' + query;
}

export function cameraPath(cameraId) {
  return '/dashboard/cameras/' + encodeURIComponent(cameraId);
}
