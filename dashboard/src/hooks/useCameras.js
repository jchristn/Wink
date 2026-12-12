import { useCallback, useMemo } from 'react';
import useRemote from './useRemote';
import { useAuth } from '../context/AuthContext';

/** Cameras the caller may see, plus a lookup from camera id to name. Empty when the caller may not read cameras. */
export function useCameras() {
  const { apiClient, can } = useAuth();
  const allowed = can('Camera', 'Read');
  const remote = useRemote(() => apiClient.listCameras(), [apiClient], { enabled: allowed });
  const cameras = useMemo(() => (remote.data && remote.data.items) || [], [remote.data]);
  const names = useMemo(() => new Map(cameras.map((c) => [c.Id, c.Name])), [cameras]);
  const nameOf = useCallback((id) => names.get(id) || id, [names]);
  return { ...remote, cameras, nameOf };
}

export default useCameras;
