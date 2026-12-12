import { useLocalSearchParams } from 'expo-router';
import { EventDetail } from '@/screens/EventDetail';

export default function EventRoute() {
  const { id } = useLocalSearchParams<{ id: string }>();
  return <EventDetail key={id} id={id} />;
}
