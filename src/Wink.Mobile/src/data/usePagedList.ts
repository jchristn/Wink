import { useCallback, useEffect, useRef, useState } from 'react';
import type { Collection } from '@dashboard/shared/client';
import type { Page, Query } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';

const PAGE_SIZE = 25;

/** A list that loads more as it is scrolled. `query` must keep its identity between renders. */
export function usePagedList<T extends { Id: string }>(collection: Collection, query: Query) {
  const client = useClient();
  const [items, setItems] = useState<T[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  const page = useRef<Page<T> | null>(null);
  const run = useRef(0);
  const busy = useRef(false);

  const load = useCallback(
    async (next: boolean) => {
      if (next && (busy.current || !page.current || page.current.endOfResults)) return;
      const mine = ++run.current;
      busy.current = true;
      setLoading(true);
      setError(null);
      try {
        const result = await client.list<T>(collection, { ...query, maxResults: PAGE_SIZE, continuationToken: next ? page.current?.continuationToken : null });
        if (mine !== run.current) return;
        page.current = result;
        setItems((old) => (next ? [...old, ...result.items.filter((x) => !old.some((y) => y.Id === x.Id))] : result.items));
      } catch (err) {
        if (mine === run.current) setError(err);
      } finally {
        if (mine === run.current) {
          busy.current = false;
          setLoading(false);
        }
      }
    },
    [client, collection, query]
  );

  useEffect(() => {
    load(false);
  }, [load]);

  return { items, error, loading, reload: () => load(false), loadMore: () => load(true) };
}
