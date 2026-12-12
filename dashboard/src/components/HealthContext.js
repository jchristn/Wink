import { createContext, useContext } from 'react';

/** Server health, polled by the dashboard shell. */
export const HealthContext = createContext({ health: null, healthError: null, refreshHealth: () => {} });

export function useHealth() {
  return useContext(HealthContext);
}
