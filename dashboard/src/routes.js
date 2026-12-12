// Route metadata drives navigation and which entries a person sees. Labels are i18n keys. `needs` is the permission that
// makes a page useful; `system` pages are for system administrators.
export const REPOSITORY_URL = 'https://github.com/jchristn/Wink';
export const APP_VERSION = '0.1.0';

export const NAV_GROUPS = [
  { id: 'top', labelKey: null, items: [{ id: 'home', path: '/dashboard/home', icon: 'home', labelKey: 'nav.home' }] },
  {
    id: 'security',
    labelKey: 'nav.groups.security',
    items: [
      { id: 'live', path: '/dashboard/live', icon: 'play', labelKey: 'nav.live', needs: ['Camera', 'Read'] },
      { id: 'events', path: '/dashboard/events', icon: 'activity', labelKey: 'nav.events', needs: ['Event', 'Read'] },
      { id: 'recordings', path: '/dashboard/recordings', icon: 'film', labelKey: 'nav.recordings', needs: ['Recording', 'Read'] },
      { id: 'cameras', path: '/dashboard/cameras', icon: 'video', labelKey: 'nav.cameras', needs: ['Camera', 'Read'] }
    ]
  },
  {
    id: 'people',
    labelKey: 'nav.groups.people',
    items: [
      { id: 'users', path: '/dashboard/users', icon: 'users', labelKey: 'nav.users', needs: ['User', 'Read'] },
      { id: 'credentials', path: '/dashboard/credentials', icon: 'key', labelKey: 'nav.credentials', needs: ['Credential', 'Read'] },
      { id: 'roles', path: '/dashboard/roles', icon: 'shield', labelKey: 'nav.roles', needs: ['Role', 'Read'] },
      { id: 'assignments', path: '/dashboard/assignments', icon: 'check', labelKey: 'nav.assignments', needs: ['Assignment', 'Read'] },
      { id: 'sessions', path: '/dashboard/sessions', icon: 'clock', labelKey: 'nav.sessions', needs: ['Session', 'Read'] },
      { id: 'tenants', path: '/dashboard/tenants', icon: 'jobs', labelKey: 'nav.tenants', system: true }
    ]
  },
  {
    id: 'observability',
    labelKey: 'nav.groups.observability',
    items: [
      { id: 'audit', path: '/dashboard/audit', icon: 'lock', labelKey: 'nav.audit', needs: ['Audit', 'Read'] },
      { id: 'request-history', path: '/dashboard/request-history', icon: 'history', labelKey: 'nav.requestHistory', needs: ['RequestHistory', 'Read'] },
      { id: 'api-explorer', path: '/dashboard/api-explorer', icon: 'explorer', labelKey: 'nav.apiExplorer' }
    ]
  },
  {
    id: 'system',
    labelKey: 'nav.groups.system',
    items: [
      { id: 'settings', path: '/dashboard/settings', icon: 'settings', labelKey: 'nav.settings' },
      { id: 'server', path: '/dashboard/server', icon: 'server', labelKey: 'nav.server' }
    ]
  }
];
