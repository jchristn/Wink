import { useLocalSearchParams } from 'expo-router';
import { CameraScreen } from '@/screens/CameraScreen';

export default function CameraRoute() {
  const { id } = useLocalSearchParams<{ id: string }>();
  return <CameraScreen key={id} id={id} />;
}
