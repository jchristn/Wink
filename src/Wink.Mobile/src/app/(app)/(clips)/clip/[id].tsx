import { router, useLocalSearchParams } from 'expo-router';
import { ClipDetail } from '@/screens/ClipDetail';

export default function ClipRoute() {
  const { id } = useLocalSearchParams<{ id: string }>();
  return <ClipDetail key={id} id={id} onDeleted={() => (router.canGoBack() ? router.back() : router.replace('/clips'))} />;
}
