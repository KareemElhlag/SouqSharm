'use client';

import { useSession } from '@souqsharm/auth';
import { AccountBadge, AppShell } from '@souqsharm/ui';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';

/** The onboarding shell around every auth screen, with the signed-in name when there is one. */
export function AuthShell({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  const session = useSession();
  const name = session.status === 'authenticated' ? session.account.displayName : null;
  return (
    <AppShell areaTitle={t('shell.area.onboarding')} account={<AccountBadge name={name} />}>
      {children}
    </AppShell>
  );
}
