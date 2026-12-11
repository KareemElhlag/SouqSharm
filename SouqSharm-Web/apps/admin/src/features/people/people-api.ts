import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, pagedSchema } from '../shared/admin-api';

export const userItemSchema = z.object({
  id: z.string(),
  accountType: z.string(),
  status: z.string(),
  displayName: z.string(),
  email: z.string().nullable().optional(),
  phone: z.string().nullable().optional(),
  emailConfirmed: z.boolean(),
  phoneConfirmed: z.boolean(),
  createdAtUtc: z.string(),
  lastLoginAtUtc: z.string().nullable().optional(),
});
export type UserItem = z.infer<typeof userItemSchema>;

export const userDetailsSchema = userItemSchema.extend({
  isVerified: z.boolean(),
  preferredLanguage: z.string(),
  suspensionReason: z.string().nullable().optional(),
  suspendedBy: z.string().nullable().optional(),
  suspendedAtUtc: z.string().nullable().optional(),
  store: z
    .object({ storeId: z.string(), storeNumber: z.string(), status: z.string() })
    .nullable()
    .optional(),
  addresses: z
    .array(
      z.object({
        id: z.string(),
        label: z.string(),
        city: z.string(),
        area: z.string(),
        street: z.string(),
        building: z.string().nullable().optional(),
        isDefault: z.boolean(),
      }),
    )
    .nullable()
    .optional(),
});
export type UserDetails = z.infer<typeof userDetailsSchema>;

export const staffItemSchema = z.object({
  id: z.string(),
  name: z.string(),
  email: z.string(),
  status: z.string(),
  permissions: z.array(z.string()),
});
export type StaffItem = z.infer<typeof staffItemSchema>;

export function fetchUsers(
  transport: Transport,
  filters: { type: string; status: string; search: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/admin/users', {
    query: {
      type: filters.type || null,
      status: filters.status || null,
      search: filters.search || null,
      page: filters.page,
      pageSize: PAGE_SIZE,
    },
    schema: pagedSchema(userItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchUser(transport: Transport, id: string, signal?: AbortSignal) {
  return transport.get(`/admin/users/${id}`, {
    schema: userDetailsSchema,
    ...(signal ? { signal } : {}),
  });
}

export function fetchStaff(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/staff', {
    schema: z.array(staffItemSchema),
    ...(signal ? { signal } : {}),
  });
}
