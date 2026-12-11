import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/admin-api';

export const reviewItemSchema = z.object({
  id: z.string(),
  target: z.string(),
  targetId: z.string(),
  customerId: z.string(),
  customerName: z.string(),
  rating: z.number().int(),
  comment: z.string().nullable().optional(),
  createdAtUtc: z.string(),
  editedAtUtc: z.string().nullable().optional(),
  isRemoved: z.boolean(),
  removedReason: z.string().nullable().optional(),
  storeId: z.string().optional(),
});
export type ReviewItem = z.infer<typeof reviewItemSchema>;

export function fetchReviews(
  transport: Transport,
  filters: { target: string; removed: string; search: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/admin/reviews', {
    query: {
      target: filters.target || null,
      removed: filters.removed === '' ? null : filters.removed === 'true',
      search: filters.search || null,
      page: filters.page,
      pageSize: PAGE_SIZE,
    },
    schema: pagedSchema(reviewItemSchema),
    ...(signal ? { signal } : {}),
  });
}
