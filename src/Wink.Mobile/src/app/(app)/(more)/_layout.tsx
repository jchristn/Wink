import { TabStack } from '@/navigation/TabStack';

export const unstable_settings = { initialRouteName: 'more' };

export default function Layout() {
  return <TabStack titles={{ more: 'mobile.nav.more', account: 'account.title', server: 'mobile.server.title', preferences: 'mobile.prefs.title', alerts: 'mobile.alerts.title' }} refresh={{ server: 'server' }} />;
}
