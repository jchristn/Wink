import { createContext, useCallback, useContext, useMemo, type ReactNode } from 'react';
import type { Camera } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { useQuery } from './useQuery';

interface CamerasValue {
  cameras: Camera[];
  error: unknown;
  loading: boolean;
  reload: () => Promise<void>;
  nameOf: (id: string) => string;
}

const CamerasContext = createContext<CamerasValue | null>(null);

/** Cameras the person may see, loaded once and shared by every tab. */
export function CamerasProvider({ children }: { children: ReactNode }) {
  const client = useClient();
  const { data, error, loading, reload } = useQuery(useCallback(() => client.listCameras(), [client]));
  const value = useMemo(() => {
    const cameras = data?.items ?? [];
    const names = new Map(cameras.map((c) => [c.Id, c.Name]));
    return { cameras, error, loading, reload, nameOf: (id: string) => names.get(id) ?? id };
  }, [data, error, loading, reload]);
  return <CamerasContext.Provider value={value}>{children}</CamerasContext.Provider>;
}

export function useCameras(): CamerasValue {
  const value = useContext(CamerasContext);
  if (!value) throw new Error('useCameras must be used within a CamerasProvider');
  return value;
}
