import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/vendor-api';

/** The shared notification inbox, same contract as the Admin dashboard. */
export const notificationItemSchema = z.object({
  id: z.string(),
  type: z.string(),
  title: z.string(),
  body: z.string(),
  data: z.string().nullable().optional(),
  createdAtUtc: z.string(),
  readAtUtc: z.string().nullable().optional(),
});
export type NotificationItem = z.infer<typeof notificationItemSchema>;

export const unreadCountSchema = z.object({ count: z.number().int() });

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
