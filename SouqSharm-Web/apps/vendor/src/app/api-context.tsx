import type { Transport } from '@souqsharm/api-client';
import { createContext, useContext } from 'react';

export const ApiContext = createContext<Transport | null>(null);

/** The app's one transport. Screens take it from here so tests can hand them a fake. */
export function useApi(): Transport {
  const transport = useContext(ApiContext);
  if (!transport) throw new Error('useApi must be used inside <AppProviders>.');
  return transport;
}
