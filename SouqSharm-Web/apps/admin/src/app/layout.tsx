import { hasPermission, useSession } from '@souqsharm/auth';
import { NotificationsRealtime } from '@souqsharm/notifications';
import { AccountBadge, AppShell, Badge, cn } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { NavLink, Outlet } from 'react-router';
import { useTranslation } from 'react-i18next';
import { fetchUnreadCount } from '../features/notifications/notifications-api';
import { PERMISSIONS } from '../features/shared/admin-api';
import { useApi } from './api-context';

type NavItem = { to: string; labelKey: string; permission?: string; end?: boolean };

const NAV: NavItem[] = [
  { to: '/', labelKey: 'nav.dashboard', end: true },
  { to: '/stores', labelKey: 'nav.stores', permission: PERMISSIONS.stores },
  { to: '/stores/review', labelKey: 'nav.reviewQueue', permission: PERMISSIONS.stores },
  { to: '/store-categories', labelKey: 'nav.storeCategories', permission: PERMISSIONS.stores },
  { to: '/products', labelKey: 'nav.products', permission: PERMISSIONS.catalog },
  { to: '/offers', labelKey: 'nav.offers', permission: PERMISSIONS.catalog },
  { to: '/product-categories', labelKey: 'nav.productCategories', permission: PERMISSIONS.catalog },
  { to: '/orders', labelKey: 'nav.orders', permission: PERMISSIONS.orders },
  { to: '/users', labelKey: 'nav.users', permission: PERMISSIONS.users },
  { to: '/staff', labelKey: 'nav.staff', permission: PERMISSIONS.staff },
  { to: '/reviews', labelKey: 'nav.reviews', permission: PERMISSIONS.moderation },
  { to: '/settings', labelKey: 'nav.settings', permission: PERMISSIONS.settings },
  { to: '/audit', labelKey: 'nav.audit', permission: PERMISSIONS.audit },
  { to: '/notifications', labelKey: 'nav.notifications' },
];

export function Layout() {
  const { t } = useTranslation();
  const session = useSession();
  const api = useApi();
  const name = session.status === 'authenticated' ? session.account.displayName : null;
  const isStaff = session.status === 'authenticated' && session.account.accountType === 'staff';
  // Showing or hiding a link is a courtesy only: the API checks the permission on every request.
  const items = isStaff
    ? NAV.filter((item) => !item.permission || hasPermission(session, item.permission))
    : [];
  const unread = useQuery({
    queryKey: ['notifications', 'unread-count'],
    queryFn: ({ signal }) => fetchUnreadCount(api, signal),
    enabled: isStaff,
  });

  return (
    <>
      {/* Unit tests render the layout without a hub; realtime stays off there (MODE check). */}
      <NotificationsRealtime
        transport={api}
        enabled={isStaff && import.meta.env.MODE !== 'test'}
        accountId={session.status === 'authenticated' ? session.account.id : null}
        notificationsHref="/admin/notifications"
      />
      <AppShell
        areaTitle={t('shell.area.admin')}
        navigation={
          items.length > 0 ? (
            <div className="flex flex-col gap-1">
              {items.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.end ?? false}
                  className={({ isActive }) =>
                    cn(
                      'flex items-center gap-2 rounded-md px-3 py-2 text-sm font-semibold hover:bg-surface-muted',
                      isActive && 'bg-surface-muted text-primary',
                    )
                  }
                >
                  {t(item.labelKey)}
                  {item.to === '/notifications' && unread.data && unread.data.count > 0 ? (
                    <Badge tone="warning">{unread.data.count}</Badge>
                  ) : null}
                </NavLink>
              ))}
              <a
                href="/account"
                className="flex items-center gap-2 rounded-md px-3 py-2 text-sm font-semibold hover:bg-surface-muted"
              >
                {t('nav.account')}
              </a>
            </div>
          ) : undefined
        }
        account={
          <AccountBadge name={name} onSignOut={name ? () => void session.signOut() : undefined} />
        }
      >
        <Outlet />
      </AppShell>
    </>
  );
}
