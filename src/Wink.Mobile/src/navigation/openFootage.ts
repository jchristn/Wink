import { router } from 'expo-router';

/** Show the recordings of a camera, from a moment or from its newest video. Opening again always starts afresh. */
export function openFootage(cameraId: string, at?: Date): void {
  router.navigate({ pathname: '/footage', params: { cameraId, at: at?.toISOString(), open: String(Date.now()) } });
}
