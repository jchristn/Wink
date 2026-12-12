import type { IconName } from '@/components/ui';

export interface NavItem {
  /** Route group of the tab. */
  group: '(live)' | '(footage)' | '(clips)' | '(events)' | '(more)';
  path: '/' | '/footage' | '/clips' | '/events' | '/more';
  /** Translation key. */
  label: string;
  icon: IconName;
  activeIcon: IconName;
  testID: string;
}

/** The tabs, which are the sidebar on tablets. */
export const NAV_ITEMS: NavItem[] = [
  { group: '(live)', path: '/', label: 'nav.live', icon: 'videocam-outline', activeIcon: 'videocam', testID: 'tab-live' },
  { group: '(footage)', path: '/footage', label: 'mobile.nav.footage', icon: 'time-outline', activeIcon: 'time', testID: 'tab-footage' },
  { group: '(clips)', path: '/clips', label: 'mobile.nav.clips', icon: 'film-outline', activeIcon: 'film', testID: 'tab-clips' },
  { group: '(events)', path: '/events', label: 'nav.events', icon: 'pulse-outline', activeIcon: 'pulse', testID: 'tab-events' },
  { group: '(more)', path: '/more', label: 'mobile.nav.more', icon: 'menu-outline', activeIcon: 'menu', testID: 'tab-more' },
];
