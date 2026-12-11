import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, localizedSchema, pagedSchema } from '../shared/vendor-api';

/** Merchant orders are read-only by design: the team moves them (admin order-requests). */
export const orderItemSchema = z.object({
  id: z.string(),
  number: z.string(),
  storeId: z.string(),
  storeNumber: z.string(),
  customerId: z.string(),
  customerName: z.string(),
  status: z.string(),
  total: z.number(),
  currency: z.string(),
  createdAtUtc: z.string(),
});
export type OrderItem = z.infer<typeof orderItemSchema>;

export const orderDetailsSchema = z.object({
  id: z.string(),
  number: z.string(),
  checkoutId: z.string(),
  storeId: z.string(),
  storeNumber: z.string(),
  customerId: z.string(),
  customerName: z.string(),
  status: z.string(),
  currency: z.string(),
  subtotal: z.number(),
  discount: z.number(),
  total: z.number(),
  createdAtUtc: z.string(),
  lines: z.array(
    z.object({
      productId: z.string(),
      variantId: z.string().nullable().optional(),
      name: localizedSchema,
      variantLabel: z.string().nullable().optional(),
      extras: z.array(z.string()),
      unitPrice: z.number(),
      unitDiscount: z.number(),
      extrasUnitPrice: z.number(),
      quantity: z.number().int(),
      total: z.number(),
    }),
  ),
  history: z.array(
    z.object({
      from: z.string().nullable().optional(),
      to: z.string(),
      note: z.string().nullable().optional(),
      actorId: z.string().nullable().optional(),
      atUtc: z.string(),
    }),
  ),
});
export type OrderDetails = z.infer<typeof orderDetailsSchema>;

export function fetchMyOrders(
  transport: Transport,
  filters: { status: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/merchant/orders', {
    query: { status: filters.status || null, page: filters.page, pageSize: PAGE_SIZE },
    schema: pagedSchema(orderItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchMyOrder(transport: Transport, id: string, signal?: AbortSignal) {
  return transport.get(`/merchant/orders/${id}`, {
    schema: orderDetailsSchema,
    ...(signal ? { signal } : {}),
  });
}
