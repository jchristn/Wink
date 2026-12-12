import { useFocusEffect } from 'expo-router';
import { useCallback, useEffect, useRef } from 'react';

/** Call `refresh` when a screen comes back to the front. The first time is covered by the initial load. */
export function useFocusRefresh(refresh: () => void): void {
  const latest = useRef(refresh);
  const first = useRef(true);
  useEffect(() => {
    latest.current = refresh;
  });
  useFocusEffect(
    useCallback(() => {
      if (first.current) first.current = false;
      else latest.current();
    }, [])
  );
}
