import { useSession } from '@souqsharm/auth';
import { AccountBadge, AppShell } from '@souqsharm/ui';
import { Outlet } from 'react-router';
import { useTranslation } from 'react-i18next';

export function Layout() {
  const { t } = useTranslation();
  const session = useSession();
  const name = session.status === 'authenticated' ? session.account.displayName : null;

  return (
    <AppShell
      areaTitle={t('shell.area.vendor')}
      account={
        <AccountBadge name={name} onSignOut={name ? () => void session.signOut() : undefined} />
      }
    >
      <Outlet />
    </AppShell>
  );
}
