import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/admin-api';

/** GET /api/admin/dashboard/summary: a section is null when the caller lacks its permission. */
export const dashboardSummarySchema = z.object({
  generatedAtUtc: z.string(),
  stores: z
    .object({
      pendingProfileEdits: z.number().int(),
      pendingMedia: z.number().int(),
      byStatus: z.record(z.string(), z.number().int()),
    })
    .nullable()
    .optional(),
  catalog: z
    .object({
      pendingProducts: z.number().int(),
      pendingOffers: z.number().int(),
      // Bookables are deferred; the count exists in the contract but no screen is built for it.
      pendingBookables: z.number().int(),
    })
    .nullable()
    .optional(),
  requests: z
    .object({
      requestedOrders: z.number().int(),
      requestedBookings: z.number().int(),
    })
    .nullable()
    .optional(),
  registrations: z
    .object({
      sinceUtc: z.string(),
      individuals: z.number().int(),
      merchants: z.number().int(),
    })
    .nullable()
    .optional(),
});
export type DashboardSummary = z.infer<typeof dashboardSummarySchema>;

export const storeProductsSchema = z.object({
  storeId: z.string(),
  storeNumber: z.string().nullable().optional(),
  pending: z.number().int(),
  approved: z.number().int(),
  rejected: z.number().int(),
  archived: z.number().int(),
  total: z.number().int(),
});

export function fetchSummary(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/dashboard/summary', {
    schema: dashboardSummarySchema,
    ...(signal ? { signal } : {}),
  });
}

export function fetchProductsByStore(transport: Transport, page: number, signal?: AbortSignal) {
  return transport.get('/admin/dashboard/products-by-store', {
    query: { page, pageSize: PAGE_SIZE },
    schema: pagedSchema(storeProductsSchema),
    ...(signal ? { signal } : {}),
  });
}
