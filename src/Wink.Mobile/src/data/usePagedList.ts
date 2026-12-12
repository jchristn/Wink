import { useCallback, useEffect, useRef, useState } from 'react';
import type { Collection } from '@dashboard/shared/client';
import type { Page, Query } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';

const PAGE_SIZE = 25;

export interface PagedList<T> {
  items: T[];
  error: unknown;
  loading: boolean;
  reload: () => void;
  loadMore: () => void;
  /** Read the first page again without a spinner, for example after a change. */
  refresh: () => void;
}

/** A list that loads more as it is scrolled. `query` must keep its identity between renders. */
export function usePagedList<T extends { Id: string }>(collection: Collection, query: Query): PagedList<T> {
  const client = useClient();
  const [items, setItems] = useState<T[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  const page = useRef<Page<T> | null>(null);
  const run = useRef(0);
  const busy = useRef(false);

  const load = useCallback(
    async (next: boolean, quiet = false) => {
      if (next && (busy.current || !page.current || page.current.endOfResults)) return;
      const mine = ++run.current;
      busy.current = true;
      if (!quiet) {
        setLoading(true);
        setError(null);
      }
      try {
        const result = await client.list<T>(collection, { ...query, maxResults: PAGE_SIZE, continuationToken: next ? page.current?.continuationToken : null });
        if (mine !== run.current) return;
        page.current = result;
        setItems((old) => (next ? [...old, ...result.items.filter((x) => !old.some((y) => y.Id === x.Id))] : result.items));
        setError(null);
      } catch (err) {
        if (mine === run.current && !quiet) setError(err);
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

  const reload = useCallback(() => void load(false), [load]);
  const loadMore = useCallback(() => void load(true), [load]);
  const refresh = useCallback(() => void load(false, true), [load]);
  return { items, error, loading, reload, loadMore, refresh };
}
