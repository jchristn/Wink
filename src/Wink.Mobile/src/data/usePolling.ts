import { useEffect, useRef } from 'react';
import { AppState } from 'react-native';

/** Call `run` every `ms` while the app is in front, and once when it comes back. Null stops it. */
export function usePolling(run: () => void, ms: number | null): void {
  const latest = useRef(run);
  useEffect(() => {
    latest.current = run;
  }, [run]);
  useEffect(() => {
    if (ms === null) return undefined;
    const timer = setInterval(() => {
      if (AppState.currentState !== 'background') latest.current();
    }, ms);
    const subscription = AppState.addEventListener('change', (state) => {
      if (state === 'active') latest.current();
    });
    return () => {
      clearInterval(timer);
      subscription.remove();
    };
  }, [ms]);
}
