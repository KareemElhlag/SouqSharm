import type { Transport } from '@souqsharm/api-client';
import { notificationItemSchema, unreadCountSchema } from '@souqsharm/notifications';
import { PAGE_SIZE, pagedSchema } from '../shared/vendor-api';

/** The shared notification inbox, same contract as the Admin dashboard. */
export function fetchNotifications(
  transport: Transport,
  unreadOnly: boolean,
  page: number,
  signal?: AbortSignal,
) {
  return transport.get('/notifications', {
    query: { unreadOnly, page, pageSize: PAGE_SIZE },
    schema: pagedSchema(notificationItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchUnreadCount(transport: Transport, signal?: AbortSignal) {
  return transport.get('/notifications/unread-count', {
    schema: unreadCountSchema,
    ...(signal ? { signal } : {}),
  });
}
