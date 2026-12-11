import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';

const listingsSection = z.object({
  byState: z.record(z.string(), z.number().int()),
  outOfStock: z.number().int().nullable().optional(),
  pendingOffers: z.number().int().nullable().optional(),
});

/** MerchantDashboardSummary: everything but `linked` is null until a store is linked. */
export const dashboardSchema = z.object({
  generatedAtUtc: z.string(),
  linked: z.boolean(),
  store: z
    .object({
      id: z.string(),
      number: z.string(),
      status: z.string(),
      hasPendingProfileEdit: z.boolean(),
      pendingMedia: z.number().int(),
    })
    .nullable()
    .optional(),
  products: listingsSection.nullable().optional(),
  bookables: listingsSection.nullable().optional(),
  requests: z
    .object({
      requestedOrders: z.number().int(),
      requestedBookings: z.number().int(),
    })
    .nullable()
    .optional(),
  reviews: z
    .object({
      sinceUtc: z.string(),
      new: z.number().int(),
      total: z.number().int(),
    })
    .nullable()
    .optional(),
});
export type DashboardSummary = z.infer<typeof dashboardSchema>;

export function fetchDashboard(transport: Transport, signal?: AbortSignal) {
  return transport.get('/merchant/dashboard/summary', {
    schema: dashboardSchema,
    ...(signal ? { signal } : {}),
  });
}
