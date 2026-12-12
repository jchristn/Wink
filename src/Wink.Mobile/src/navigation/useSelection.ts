import { router, type Href } from 'expo-router';
import { useCallback, useState } from 'react';
import { useLayout } from './useLayout';

/** Selection in a list: beside the list when both fit, otherwise on a page of its own. */
export function useSelection(routeFor: (id: string) => Href) {
  const { split } = useLayout();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const select = useCallback(
    (id: string) => {
      if (split) setSelectedId(id);
      else router.push(routeFor(id));
    },
    [split, routeFor]
  );
  const clear = useCallback(() => setSelectedId(null), []);
  return { selectedId, select, clear, split };
}
