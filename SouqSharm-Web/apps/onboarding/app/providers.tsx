'use client';

import { SessionProvider } from '@souqsharm/auth';
import { UiProvider } from '@souqsharm/ui';
import type { ReactNode } from 'react';
import { runtime } from '../src/app/runtime';

export function Providers({ children }: { children: ReactNode }) {
  return (
    <UiProvider>
      <SessionProvider store={runtime.session}>{children}</SessionProvider>
    </UiProvider>
  );
}
