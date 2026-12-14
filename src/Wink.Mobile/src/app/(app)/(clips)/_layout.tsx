import { TabStack } from '@/navigation/TabStack';

export const unstable_settings = { initialRouteName: 'clips' };

export default function Layout() {
  return <TabStack titles={{ clips: 'mobile.nav.clips', 'clip/[id]': 'mobile.clip.one' }} refresh={{ clips: 'clips', 'clip/[id]': 'clip' }} />;
}
