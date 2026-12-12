import { TabStack } from '@/navigation/TabStack';

export const unstable_settings = { initialRouteName: 'events' };

export default function Layout() {
  return <TabStack titles={{ events: 'nav.events', 'event/[id]': 'mobile.events.one' }} />;
}
