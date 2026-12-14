import { useFocusEffect } from 'expo-router';
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { AUTO_REFRESH_SECONDS } from '@dashboard/shared/autoRefresh';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';
import { usePolling } from './usePolling';

/** The screens with an auto-refresh choice, and how often each refreshes until the person picks another. */
export const AUTO_REFRESH_DEFAULTS = {
  live: 15,
  camera: 15,
  footage: 30,
  clips: 30,
  clip: 0,
  events: 15,
  event: 0,
  server: 0,
} as const;

export type AutoRefreshScreen = keyof typeof AUTO_REFRESH_DEFAULTS;

interface AutoRefreshValue {
  secondsOf: (screen: AutoRefreshScreen) => number;
  choose: (screen: AutoRefreshScreen, seconds: number) => void;
}

const AutoRefreshContext = createContext<AutoRefreshValue | null>(null);

function parse(text: string | null): Partial<Record<AutoRefreshScreen, number>> {
  try {
    const value: unknown = text ? JSON.parse(text) : null;
    return value && typeof value === 'object' ? (value as Partial<Record<AutoRefreshScreen, number>>) : {};
  } catch {
    return {};
  }
}

/** Each screen's auto-refresh choice, kept with the app's other settings on this phone. */
export function AutoRefreshProvider({ children }: { children: ReactNode }) {
  const [chosen, setChosen] = useState<Partial<Record<AutoRefreshScreen, number>>>({});
  useEffect(() => {
    let current = true;
    void readPref(PREF_KEYS.autoRefresh).then((text) => {
      if (current) setChosen((c) => ({ ...parse(text), ...c }));
    });
    return () => {
      current = false;
    };
  }, []);

  const secondsOf = useCallback(
    (screen: AutoRefreshScreen) => {
      const value = chosen[screen];
      return value !== undefined && AUTO_REFRESH_SECONDS.includes(value) ? value : AUTO_REFRESH_DEFAULTS[screen];
    },
    [chosen]
  );
  const choose = useCallback((screen: AutoRefreshScreen, seconds: number) => {
    setChosen((c) => {
      const next = { ...c, [screen]: seconds };
      void writePref(PREF_KEYS.autoRefresh, JSON.stringify(next));
      return next;
    });
  }, []);

  const value = useMemo(() => ({ secondsOf, choose }), [secondsOf, choose]);
  return <AutoRefreshContext.Provider value={value}>{children}</AutoRefreshContext.Provider>;
}

/** The choice of a screen and a way to change it. Outside the provider (in tests of one part), the screen's default. */
export function useAutoRefreshChoice(screen: AutoRefreshScreen): { seconds: number; choose: (seconds: number) => void } {
  const context = useContext(AutoRefreshContext);
  return {
    seconds: context ? context.secondsOf(screen) : AUTO_REFRESH_DEFAULTS[screen],
    choose: (seconds: number) => context?.choose(screen, seconds),
  };
}

/**
 * Runs `run` at the screen's chosen rate while the screen is in front and the app is open, and once when the app comes
 * back. `enabled` false pauses it, for example on a day that is over.
 */
export function useAutoRefresh(screen: AutoRefreshScreen, run: () => void, enabled = true): void {
  const { seconds } = useAutoRefreshChoice(screen);
  const [focused, setFocused] = useState(false);
  useFocusEffect(
    useCallback(() => {
      setFocused(true);
      return () => setFocused(false);
    }, [])
  );
  usePolling(run, focused && enabled && seconds ? seconds * 1000 : null);
}
