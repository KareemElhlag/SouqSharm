import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { localizedSchema } from '../shared/vendor-api';

/** StoreDetailsResponse for the owner's own store (the store comes from the account link). */
export const storeDetailsSchema = z.object({
  id: z.string(),
  storeNumber: z.string(),
  categoryId: z.string(),
  status: z.string(),
  capabilities: z.number().int(),
  currency: z.string(),
  allows360Media: z.boolean(),
  ownerUserId: z.string().nullable().optional(),
  name: localizedSchema.nullable().optional(),
  description: localizedSchema.nullable().optional(),
  pendingRevisionId: z.string().nullable().optional(),
  statusHistory: z.array(
    z.object({
      from: z.string(),
      to: z.string(),
      reason: z.string().nullable().optional(),
      actorId: z.string(),
      atUtc: z.string(),
    }),
  ),
  media: z.array(
    z.object({
      id: z.string(),
      fileKey: z.string(),
      kind: z.string(),
      role: z.string(),
      sortOrder: z.number().int(),
      state: z.string(),
      rejectionReason: z.string().nullable().optional(),
      url: z.string().nullable().optional(),
    }),
  ),
  location: z
    .object({
      latitude: z.number(),
      longitude: z.number(),
      address: z.string().nullable().optional(),
    })
    .nullable()
    .optional(),
  addressPublished: z.boolean().optional(),
  directContact: z.object({ phone: z.string(), address: z.string() }).nullable().optional(),
});
export type StoreDetails = z.infer<typeof storeDetailsSchema>;
export type StoreMedia = StoreDetails['media'][number];

export function fetchMyStore(transport: Transport, signal?: AbortSignal) {
  return transport.get('/merchant/store', {
    schema: storeDetailsSchema,
    ...(signal ? { signal } : {}),
  });
}
