import { useCallback, useEffect, useRef, useState } from 'react';

/** Load one value, with error, loading, and reload. `loader` must be stable (useCallback). */
export function useQuery<T>(loader: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  const run = useRef(0);

  const reload = useCallback(async () => {
    const mine = ++run.current;
    setLoading(true);
    setError(null);
    try {
      const result = await loader();
      if (mine === run.current) setData(result);
    } catch (err) {
      if (mine === run.current) setError(err);
    } finally {
      if (mine === run.current) setLoading(false);
    }
  }, [loader]);

  useEffect(() => {
    reload();
    return () => {
      run.current += 1;
    };
  }, [reload]);

  return { data, error, loading, reload, setData };
}
