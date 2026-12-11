import { z } from 'zod';

/**
 * One notification, same shape on REST (GET /api/notifications) and on the realtime
 * `notificationReceived` hub event: { id, type, title, body, data, createdAtUtc, readAtUtc }.
 * The server persists first and pushes post-commit, so REST is always the truth to resync from.
 */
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
