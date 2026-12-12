import { useLocalSearchParams } from 'expo-router';
import { FootageScreen } from '@/screens/FootageScreen';

export default function FootageRoute() {
  const { cameraId, at, open } = useLocalSearchParams<{ cameraId?: string; at?: string; open?: string }>();
  return <FootageScreen key={open ?? cameraId} cameraId={cameraId} at={at} />;
}
