import { SessionProvider, type SessionStore } from '@souqsharm/auth';
import { UiProvider } from '@souqsharm/ui';
import type { ReactNode } from 'react';

export function AppProviders({
  session,
  children,
}: {
  session: SessionStore;
  children: ReactNode;
}) {
  return (
    <UiProvider>
      <SessionProvider store={session}>{children}</SessionProvider>
    </UiProvider>
  );
}
