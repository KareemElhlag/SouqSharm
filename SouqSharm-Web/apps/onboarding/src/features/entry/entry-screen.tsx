'use client';

import { AccountBadge, AppShell } from '@souqsharm/ui';
import { useTranslation } from 'react-i18next';
import { SignInForm } from '../sign-in';

/** The sign-in page at "/". Dashboards live at /admin and /vendor on the same origin. */
export function EntryScreen() {
  const { t } = useTranslation();
  return (
    <AppShell areaTitle={t('shell.area.onboarding')} account={<AccountBadge name={null} />}>
      <SignInForm />
    </AppShell>
  );
}
