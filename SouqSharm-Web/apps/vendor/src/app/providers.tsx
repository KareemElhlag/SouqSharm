import { SessionProvider, type SessionStore } from '@souqsharm/auth';
import { UiProvider } from '@souqsharm/ui';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useState, type ReactNode } from 'react';
import { isApiError, type Transport } from '@souqsharm/api-client';
import { ApiContext } from './api-context';

export function makeClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        // A 401/403/422 will not change by asking again; a dropped connection or a 5xx might.
        retry: (count, error) =>
          count < 2 &&
          !(isApiError(error) && ['unauthorized', 'forbidden', 'validation'].includes(error.kind)),
      },
    },
  });
}

export function AppProviders({
  session,
  transport,
  queryClient,
  children,
}: {
  session: SessionStore;
  transport: Transport;
  /** Tests pass their own client (no retries); the app makes its own. */
  queryClient?: QueryClient;
  children: ReactNode;
}) {
  const [created] = useState(makeClient);
  const client = queryClient ?? created;
  return (
    <UiProvider>
      <SessionProvider store={session}>
        <ApiContext.Provider value={transport}>
          <QueryClientProvider client={client}>{children}</QueryClientProvider>
        </ApiContext.Provider>
      </SessionProvider>
    </UiProvider>
  );
}
