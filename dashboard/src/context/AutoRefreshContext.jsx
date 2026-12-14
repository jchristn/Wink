import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { STORAGE_KEYS, readStorage, writeStorage } from '../utils/storage';
import { AUTO_REFRESH_SECONDS, pageKeyOf } from '../shared/autoRefresh';

const AutoRefreshContext = createContext(null);

/**
 * Auto-refresh for the page on screen. Each page has its own choice of None or a number of seconds, kept in the browser,
 * and a default the page sets for itself. While a choice is running, `tick` goes up at that rate, but not while the tab
 * is hidden. A hidden tab catches up with one refresh when it is shown again.
 */
export function AutoRefreshProvider({ children }) {
  const location = useLocation();
  const page = pageKeyOf(location.pathname);
  const [chosen, setChosen] = useState(() => readStorage(STORAGE_KEYS.autoRefresh, {}) || {});
  const [defaults, setDefaults] = useState({});
  const [tick, setTick] = useState(0);
  const missed = useRef(false);

  const stored = chosen[page];
  const seconds = AUTO_REFRESH_SECONDS.includes(stored) ? stored : defaults[page] || 0;

  const setSeconds = useCallback(
    (value) => {
      setChosen((c) => {
        const next = { ...c, [page]: value };
        writeStorage(STORAGE_KEYS.autoRefresh, next);
        return next;
      });
    },
    [page]
  );

  const setDefault = useCallback(
    (value) => {
      setDefaults((d) => (d[page] === value ? d : { ...d, [page]: value }));
    },
    [page]
  );

  useEffect(() => {
    if (!seconds) return undefined;
    const timer = setInterval(() => {
      if (typeof document !== 'undefined' && document.hidden) missed.current = true;
      else setTick((n) => n + 1);
    }, seconds * 1000);
    const onVisible = () => {
      if (!document.hidden && missed.current) {
        missed.current = false;
        setTick((n) => n + 1);
      }
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => {
      clearInterval(timer);
      document.removeEventListener('visibilitychange', onVisible);
    };
  }, [seconds, page]);

  const value = useMemo(() => ({ page, seconds, setSeconds, setDefault, tick }), [page, seconds, setSeconds, setDefault, tick]);
  return <AutoRefreshContext.Provider value={value}>{children}</AutoRefreshContext.Provider>;
}

/** The auto-refresh of the page on screen, or null outside the dashboard shell (for example in tests of one component). */
export function useAutoRefresh() {
  return useContext(AutoRefreshContext);
}

/** Calls `callback` each time the page's auto-refresh comes round. Not on the first render. */
export function useAutoRefreshTick(callback) {
  const context = useContext(AutoRefreshContext);
  const tick = context ? context.tick : 0;
  const latest = useRef(callback);
  useEffect(() => {
    latest.current = callback;
  }, [callback]);
  const first = useRef(tick);
  useEffect(() => {
    if (tick !== first.current && latest.current) latest.current();
  }, [tick]);
}

/** Sets how often the page on screen refreshes until the person chooses otherwise. */
export function useAutoRefreshDefault(seconds) {
  const context = useContext(AutoRefreshContext);
  const setDefault = context ? context.setDefault : null;
  useEffect(() => {
    if (setDefault) setDefault(seconds);
  }, [setDefault, seconds]);
}

export default AutoRefreshContext;
