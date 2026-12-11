import { useSession } from '@souqsharm/auth';
import { NotificationsRealtime } from '@souqsharm/notifications';
import { AccountBadge, AppShell, Badge, cn } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { NavLink, Outlet } from 'react-router';
import { useTranslation } from 'react-i18next';
import { fetchUnreadCount } from '../features/notifications/notifications-api';
import { useApi } from './api-context';

const NAV = [
  { to: '/', labelKey: 'nav.dashboard', end: true },
  { to: '/store', labelKey: 'nav.myStore' },
  { to: '/products', labelKey: 'nav.products' },
  { to: '/stock', labelKey: 'nav.stock' },
  { to: '/offers', labelKey: 'nav.offers' },
  { to: '/orders', labelKey: 'nav.orders' },
  { to: '/reviews', labelKey: 'nav.reviews' },
  { to: '/files', labelKey: 'nav.files' },
  { to: '/notifications', labelKey: 'nav.notifications' },
] as const;

export function Layout() {
  const { t } = useTranslation();
  const session = useSession();
  const api = useApi();
  const name = session.status === 'authenticated' ? session.account.displayName : null;
  const isMerchant =
    session.status === 'authenticated' && session.account.accountType === 'merchant';
  const unread = useQuery({
    queryKey: ['notifications', 'unread-count'],
    queryFn: ({ signal }) => fetchUnreadCount(api, signal),
    enabled: isMerchant,
  });

  return (
    <>
      {/* Unit tests render the layout without a hub; realtime stays off there (MODE check). */}
      <NotificationsRealtime
        transport={api}
        enabled={isMerchant && import.meta.env.MODE !== 'test'}
        accountId={session.status === 'authenticated' ? session.account.id : null}
        notificationsHref="/vendor/notifications"
      />
      <AppShell
        areaTitle={t('shell.area.vendor')}
        navigation={
          isMerchant ? (
            <div className="flex flex-col gap-1">
              {NAV.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={'end' in item ? item.end : false}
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
