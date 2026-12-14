import { TabStack } from '@/navigation/TabStack';

export const unstable_settings = { initialRouteName: 'footage' };

export default function Layout() {
  return <TabStack titles={{ footage: 'mobile.nav.footage' }} back={{ footage: { href: '/', label: 'mobile.nav.backToLive' } }} refresh={{ footage: 'footage' }} />;
}
