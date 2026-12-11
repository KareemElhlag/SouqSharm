import { hasPermission, useSession } from '@souqsharm/auth';
import { AccountBadge, AppShell, cn } from '@souqsharm/ui';
import { NavLink, Outlet } from 'react-router';
import { useTranslation } from 'react-i18next';

export function Layout() {
  const { t } = useTranslation();
  const session = useSession();
  const name = session.status === 'authenticated' ? session.account.displayName : null;
  // Showing or hiding a link is a courtesy only: the API checks stores.manage on every request.
  const canSeeStores = hasPermission(session, 'stores.manage');

  return (
    <AppShell
      areaTitle={t('shell.area.admin')}
      navigation={
        canSeeStores ? (
          <NavLink
            to="/stores"
            className={({ isActive }) =>
              cn(
                'block rounded-md px-3 py-2 text-sm font-semibold hover:bg-surface-muted',
                isActive && 'bg-surface-muted text-primary',
              )
            }
          >
            {t('nav.stores')}
          </NavLink>
        ) : undefined
      }
      account={
        <AccountBadge name={name} onSignOut={name ? () => void session.signOut() : undefined} />
      }
    >
      <Outlet />
    </AppShell>
  );
}
