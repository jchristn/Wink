import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import useInterval from './useInterval';

const POLL_MS = 10000;
const RUNNING_POLL_MS = 2000;

/**
 * State of the search for cameras, polled while the page is open. `onSearched` runs after each finished search, so a page
 * can load the cameras again.
 */
export function useDiscovery(onSearched) {
  const { apiClient } = useAuth();
  const [status, setStatus] = useState(null);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const lastRun = useRef(null);
  const notify = useRef(onSearched);
  notify.current = onSearched;

  const take = useCallback((next) => {
    setStatus(next);
    setError(null);
    if (lastRun.current !== null && next.LastRunUtc !== lastRun.current && notify.current) notify.current();
    lastRun.current = next.LastRunUtc || '';
    return next;
  }, []);

  const reload = useCallback(() => apiClient.getDiscovery().then(take).catch(setError), [apiClient, take]);
  useEffect(() => {
    reload();
  }, [reload]);
  const searching = busy || !!(status && status.Running);
  useInterval(reload, busy ? null : searching ? RUNNING_POLL_MS : POLL_MS);

  /** Run an action that searches. Rejects when the server refuses it. */
  const run = async (action) => {
    setBusy(true);
    try {
      return take(await action());
    } finally {
      setBusy(false);
      if (notify.current) notify.current();
    }
  };

  return {
    status,
    error,
    searching,
    reload,
    search: () => run(() => apiClient.runDiscovery()).catch(setError),
    setNetworks: (networks) => run(() => apiClient.setDiscoveryNetworks(networks))
  };
}

export default useDiscovery;
