import { TabStack } from '@/navigation/TabStack';

export const unstable_settings = { initialRouteName: 'index' };

export default function Layout() {
  return <TabStack titles={{ index: 'nav.live', 'camera/[id]': 'cameras.camera', 'camera-settings/[id]': 'cameras.settings' }} refresh={{ index: 'live', 'camera/[id]': 'camera' }} />;
}
