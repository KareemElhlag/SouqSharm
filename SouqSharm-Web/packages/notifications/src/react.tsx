import type { Transport } from '@souqsharm/api-client';
import { Alert, Button } from '@souqsharm/ui';
import { useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { createNotificationsRealtime, type HubConnectionLike } from './realtime';
import type { NotificationItem } from './schemas';

/**
 * Live notifications for a dashboard: connects while `enabled` for one account, keeps the unread
 * badge and the inbox list in sync, and shows the newest arrival as a dismissible banner.
 *
 * Sync model: the server persists first and pushes post-commit, so REST is the truth. Every
 * (re)connect invalidates the `['notifications']` queries (list + unread count refetch, covering
 * anything missed while disconnected); a live push bumps the cached unread count at once and
 * invalidates the same queries, so the list inserts the item without a refresh and marking read
 * (which already invalidates) keeps the badge honest.
 *
 * The effect is keyed by account: sign-out disables it (clean stop), an account switch stops the
 * old connection before starting the new one, and a server-side session revocation disconnects
 * the hub, after which the reconnect session check stops instead of looping on a dead session.
 */
export function NotificationsRealtime({
  transport,
  enabled,
  accountId,
  notificationsHref,
  createConnection,
}: {
  transport: Transport;
  enabled: boolean;
  accountId: string | null;
  /** Where the banner's open action goes, e.g. /admin/notifications (same origin, fixed by the app). */
  notificationsHref: string;
  /** Test seam; the app uses the real cookie-authenticated connection. */
  createConnection?: () => HubConnectionLike;
}) {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [latest, setLatest] = useState<NotificationItem | null>(null);

  useEffect(() => {
    if (!enabled || !accountId) return;
    const realtime = createNotificationsRealtime({
      transport,
      ...(createConnection ? { createConnection } : {}),
      onNotification: (notification) => {
        setLatest(notification);
        if (!notification.readAtUtc) {
          queryClient.setQueryData<{ count: number }>(['notifications', 'unread-count'], (old) =>
            old ? { count: old.count + 1 } : old,
          );
        }
        void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      },
      onSync: () => {
        void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      },
    });
    realtime.start();
    return () => {
      realtime.stop();
      setLatest(null);
    };
  }, [transport, enabled, accountId, createConnection, queryClient]);

  if (!latest) return null;
  return (
    <div className="fixed bottom-4 end-4 z-50 w-[min(24rem,calc(100vw-2rem))]">
      <Alert
        tone="info"
        role="status"
        title={latest.title}
        actions={
          <Button
            variant="ghost"
            aria-label={t('notifications.dismiss')}
            onClick={() => setLatest(null)}
          >
            ×
          </Button>
        }
      >
        <p>{latest.body}</p>
        <a
          href={notificationsHref}
          className="font-semibold underline-offset-4 hover:underline"
          onClick={() => setLatest(null)}
        >
          {t('notifications.open')}
        </a>
      </Alert>
    </div>
  );
}
