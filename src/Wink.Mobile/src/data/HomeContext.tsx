import { createContext, useCallback, useContext, useMemo, type ReactNode } from 'react';
import type { Camera, Overview } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { useAutoRefreshChoice } from './AutoRefreshContext';
import { usePolling } from './usePolling';
import { useQuery } from './useQuery';

interface HomeValue {
  cameras: Camera[];
  error: unknown;
  loading: boolean;
  overview: Overview | null;
  reload: () => Promise<void>;
  /** Update without a spinner, for example after a change. */
  refresh: () => Promise<void>;
  nameOf: (id: string) => string;
}

const HomeContext = createContext<HomeValue | null>(null);
/** While the server is still connecting to a camera, such as one that was just set up. */
const CHECKING_MS = 3000;

/**
 * The cameras and totals of the home, kept current and shared by every tab. They refresh at the rate chosen on the Live
 * screen, which also keeps the tab badges current.
 */
export function HomeProvider({ children }: { children: ReactNode }) {
  const client = useClient();
  const cameras = useQuery(useCallback(() => client.listCameras(), [client]));
  const overview = useQuery(useCallback(() => client.getOverview(), [client]));
  const { reload: reloadCameras, refresh: refreshCameras } = cameras;
  const { refresh: refreshOverview } = overview;

  const refresh = useCallback(async () => void (await Promise.all([refreshCameras(), refreshOverview()])), [refreshCameras, refreshOverview]);
  const reload = useCallback(async () => void (await Promise.all([reloadCameras(), refreshOverview()])), [reloadCameras, refreshOverview]);
  const { seconds } = useAutoRefreshChoice('live');
  usePolling(refresh, cameras.data?.items.some((c) => c.Active && c.Status === 'Unknown') ? CHECKING_MS : seconds ? seconds * 1000 : null);

  const value = useMemo(() => {
    const items = cameras.data?.items ?? [];
    const names = new Map(items.map((c) => [c.Id, c.Name]));
    return { cameras: items, error: cameras.error, loading: cameras.loading, overview: overview.data, reload, refresh, nameOf: (id: string) => names.get(id) ?? id };
  }, [cameras.data, cameras.error, cameras.loading, overview.data, reload, refresh]);
  return <HomeContext.Provider value={value}>{children}</HomeContext.Provider>;
}

export function useHome(): HomeValue {
  const value = useContext(HomeContext);
  if (!value) throw new Error('useHome must be used within a HomeProvider');
  return value;
}
