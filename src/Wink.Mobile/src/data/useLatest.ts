import { useEffect, useRef, type RefObject } from 'react';

/** A ref that always holds the latest value, for timers and listeners that must not start over when it changes. */
export function useLatest<T>(value: T): RefObject<T> {
  const ref = useRef(value);
  useEffect(() => {
    ref.current = value;
  }, [value]);
  return ref;
}

/** The value a ref holds now. For callbacks that read a ref when they run, not when they are made. */
export function latest<T>(ref: RefObject<T>): T {
  return ref.current;
}
