import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/vendor-api';

/** OfferListItem carries ids only (no product name): the screen resolves names from my products. */
export const offerItemSchema = z.object({
  id: z.string(),
  productId: z.string(),
  storeId: z.string(),
  kind: z.string(),
  value: z.number(),
  startsAtUtc: z.string(),
  endsAtUtc: z.string(),
  approvalState: z.string(),
  rejectionReason: z.string().nullable().optional(),
  isCancelled: z.boolean(),
  version: z.number().int(),
});
export type OfferItem = z.infer<typeof offerItemSchema>;

export function fetchMyOffers(transport: Transport, page: number, signal?: AbortSignal) {
  return transport.get('/merchant/offers', {
    query: { page, pageSize: PAGE_SIZE },
    schema: pagedSchema(offerItemSchema),
    ...(signal ? { signal } : {}),
  });
}
