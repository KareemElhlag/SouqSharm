import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/vendor-api';

/** ReviewItem on the merchant's store and its listings. Read-only: no reply endpoint exists. */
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

export function fetchMyReviews(transport: Transport, page: number, signal?: AbortSignal) {
  return transport.get('/merchant/store/reviews', {
    query: { page, pageSize: PAGE_SIZE },
    schema: pagedSchema(reviewItemSchema),
    ...(signal ? { signal } : {}),
  });
}
