import { useCallback, useEffect, useRef, useState } from 'react';

/** Load one value, with error, loading, and reload. `loader` must be stable (useCallback). */
export function useQuery<T>(loader: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  const run = useRef(0);

  /** `quiet` keeps what is on screen when a background refresh fails. */
  const load = useCallback(
    async (quiet: boolean) => {
      const mine = ++run.current;
      if (!quiet) {
        setLoading(true);
        setError(null);
      }
      try {
        const result = await loader();
        if (mine !== run.current) return;
        setData(result);
        setError(null);
      } catch (err) {
        if (mine === run.current && !quiet) setError(err);
      } finally {
        if (mine === run.current) setLoading(false);
      }
    },
    [loader]
  );

  useEffect(() => {
    load(false);
    return () => {
      run.current += 1;
    };
  }, [load]);

  const reload = useCallback(() => load(false), [load]);
  const refresh = useCallback(() => load(true), [load]);
  return { data, error, loading, reload, refresh, setData };
}
