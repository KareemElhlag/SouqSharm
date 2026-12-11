import { Badge, Button, Checkbox } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate, pageFromParams } from '../shared/vendor-api';
import {
  ActionFeedback,
  PageTitle,
  Pager,
  QueryState,
  VendorScreen,
  useAction,
} from '../shared/ui';
import { fetchNotifications, fetchUnreadCount } from './notifications-api';

/** The shared inbox, same behaviour as the Admin dashboard's. */
export function NotificationsScreen() {
  return (
    <VendorScreen resourceKey="vendor.notifications.resource">
      <Notifications />
    </VendorScreen>
  );
}

function Notifications() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['notifications']]);
  const [params, setParams] = useSearchParams();
  const unreadOnly = params.get('unread') === '1';
  const page = pageFromParams(params);

  const unread = useQuery({
    queryKey: ['notifications', 'unread-count'],
    queryFn: ({ signal }) => fetchUnreadCount(api, signal),
  });
  const query = useQuery({
    queryKey: ['notifications', { unreadOnly, page }],
    queryFn: ({ signal }) => fetchNotifications(api, unreadOnly, page, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { unreadOnly?: boolean; page?: number }) {
    const merged = { unreadOnly, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.unreadOnly) out.set('unread', '1');
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.notifications.title" introKey="vendor.notifications.intro" />
      <ActionFeedback action={action} />
      <div className="flex flex-wrap items-center gap-3 rounded-md border border-border bg-surface p-3">
        <Badge tone={unread.data && unread.data.count > 0 ? 'warning' : 'neutral'}>
          {t('vendor.notifications.unreadCount', { count: unread.data?.count ?? 0 })}
        </Badge>
        <label className="flex items-center gap-2 text-sm font-semibold">
          <Checkbox
            checked={unreadOnly}
            onCheckedChange={(value) => apply({ unreadOnly: value === true })}
          />
          {t('vendor.notifications.unreadOnly')}
        </label>
        <Button
          variant="secondary"
          disabled={action.pending || !unread.data || unread.data.count === 0}
          onClick={() => void action.run(() => api.post('/notifications/read-all'))}
        >
          {t('vendor.notifications.markAllRead')}
        </Button>
      </div>
      <QueryState
        query={query}
        resourceKey="vendor.notifications.resource"
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={unreadOnly}
        onClearFilters={() => setParams({})}
      >
        {(data) => (
          <>
            <ul className="flex flex-col gap-3">
              {data.items.map((item) => (
                <li
                  key={item.id}
                  className="flex flex-col gap-1 rounded-md border border-border bg-surface p-4 text-sm"
                >
                  <div className="flex flex-wrap items-center gap-2">
                    <strong>{item.title}</strong>
                    {!item.readAtUtc ? (
                      <Badge tone="warning">{t('vendor.notifications.unread')}</Badge>
                    ) : null}
                    <span className="text-muted">
                      {formatDate(item.createdAtUtc, i18n.language)}
                    </span>
                  </div>
                  <p>{item.body}</p>
                  {!item.readAtUtc ? (
                    <div>
                      <Button
                        variant="secondary"
                        disabled={action.pending}
                        onClick={() =>
                          void action.run(() => api.post(`/notifications/${item.id}/read`))
                        }
                      >
                        {t('vendor.notifications.markRead')}
                      </Button>
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
            <Pager page={data} onGo={(next) => apply({ page: next })} />
          </>
        )}
      </QueryState>
    </section>
  );
}
