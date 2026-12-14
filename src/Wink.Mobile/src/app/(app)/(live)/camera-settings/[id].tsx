import { useLocalSearchParams } from 'expo-router';
import { CameraSettingsScreen } from '@/screens/CameraSettingsScreen';

export default function CameraSettingsRoute() {
  const { id } = useLocalSearchParams<{ id: string }>();
  return <CameraSettingsScreen key={id} id={id} />;
}
