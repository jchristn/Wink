import { useCallback, useMemo } from 'react';
import useRemote from './useRemote';
import { useAuth } from '../context/AuthContext';

/** Every camera, plus a lookup from camera id to name. */
export function useCameras() {
  const { apiClient } = useAuth();
  const remote = useRemote(() => apiClient.listCameras(), [apiClient]);
  const cameras = useMemo(() => (remote.data && remote.data.items) || [], [remote.data]);
  const names = useMemo(() => new Map(cameras.map((c) => [c.Id, c.Name])), [cameras]);
  const nameOf = useCallback((id) => names.get(id) || id, [names]);
  return { ...remote, cameras, nameOf };
}

export default useCameras;
