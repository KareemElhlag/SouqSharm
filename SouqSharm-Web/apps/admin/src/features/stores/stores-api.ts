import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { localizedSchema, pagedSchema } from '../shared/admin-api';

/**
 * GET /api/admin/stores (permission stores.manage). Shapes are read from the backend code
 * (StoreListItem, PagedList<T>), not from an OpenAPI snapshot: the first run against a live API confirms them.
 */
export const storeStatusSchema = z.enum(['Draft', 'Active', 'Suspended', 'Closed']);
export type StoreStatus = z.infer<typeof storeStatusSchema>;
export const storeStatuses = storeStatusSchema.options;

export const storeListItemSchema = z.object({
  id: z.string(),
  number: z.string(),
  categoryId: z.string(),
  // Unknown future statuses must not break the whole list, so the status stays a string here and the screen
  // falls back to showing it as it is.
  status: z.string(),
  name: z.record(z.string(), z.string()).nullable().optional(),
  ownerUserId: z.string().nullable().optional(),
  hasPendingEdit: z.boolean(),
  pendingMedia: z.number().int(),
  createdAtUtc: z.string(),
});
export type StoreListItem = z.infer<typeof storeListItemSchema>;

export const storePageSchema = z.object({
  items: z.array(storeListItemSchema),
  page: z.number().int(),
  pageSize: z.number().int(),
  totalCount: z.number().int(),
  totalPages: z.number().int(),
  hasPrevious: z.boolean(),
  hasNext: z.boolean(),
});
export type StorePage = z.infer<typeof storePageSchema>;

export const PAGE_SIZE = 20;
export const SEARCH_MAX = 100;

export type StoreFilters = {
  readonly status: StoreStatus | null;
  readonly search: string;
  readonly number: string;
  readonly page: number;
};

export const noFilters: StoreFilters = { status: null, search: '', number: '', page: 1 };

/** Reads the address. Anything that is not a valid value is dropped, never sent to the server. */
export function filtersFromParams(params: URLSearchParams): StoreFilters {
  const status = storeStatusSchema.safeParse(params.get('status'));
  const page = Number.parseInt(params.get('page') ?? '1', 10);
  return {
    status: status.success ? status.data : null,
    search: (params.get('search') ?? '').trim().slice(0, SEARCH_MAX),
    number: (params.get('number') ?? '').trim().slice(0, 20),
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

/** Writes the address. Defaults are left out so a clean list has a clean URL. */
export function paramsFromFilters(filters: StoreFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.status) params.set('status', filters.status);
  if (filters.search) params.set('search', filters.search);
  if (filters.number) params.set('number', filters.number);
  if (filters.page > 1) params.set('page', String(filters.page));
  return params;
}

export function hasActiveFilters(filters: StoreFilters): boolean {
  return Boolean(filters.status || filters.search || filters.number);
}

export const storesQueryKey = (filters: StoreFilters) => ['admin', 'stores', filters] as const;

export function fetchStores(
  transport: Transport,
  filters: StoreFilters,
  signal?: AbortSignal,
): Promise<StorePage> {
  return transport.get('/admin/stores', {
    query: {
      status: filters.status,
      search: filters.search || null,
      number: filters.number || null,
      page: filters.page,
      pageSize: PAGE_SIZE,
    },
    schema: storePageSchema,
    ...(signal ? { signal } : {}),
  });
}

/** The store's name in the active language, then Arabic, then English, then any language it has. */
export function storeName(name: StoreListItem['name'], language: string): string | null {
  if (!name) return null;
  const order = [language, 'ar', 'en', ...Object.keys(name)];
  for (const key of order) {
    const value = name[key]?.trim();
    if (value) return value;
  }
  return null;
}

/** GET /api/admin/stores/{id} (StoreDetailsResponse). */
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
  // Only the id of the waiting profile edit is exposed; its texts are not (documented backend gap).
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

export const storeCategorySchema = z.object({
  id: z.string(),
  slug: z.string(),
  name: localizedSchema,
  allowsDirectContact: z.boolean(),
  defaultCapabilities: z.number().int(),
});
export type StoreCategory = z.infer<typeof storeCategorySchema>;

export const merchantItemSchema = z.object({
  userId: z.string(),
  displayName: z.string(),
  email: z.string().nullable().optional(),
  phone: z.string().nullable().optional(),
  accountStatus: z.string(),
  emailConfirmed: z.boolean(),
  canBeLinked: z.boolean(),
  storeId: z.string().nullable().optional(),
  storeNumber: z.string().nullable().optional(),
  storeStatus: z.string().nullable().optional(),
  createdAtUtc: z.string(),
});
export type MerchantItem = z.infer<typeof merchantItemSchema>;

export const reviewQueueItemSchema = z.object({
  storeId: z.string(),
  storeNumber: z.string(),
  kind: z.string(),
  itemId: z.string(),
  submittedAtUtc: z.string(),
});
export type ReviewQueueItem = z.infer<typeof reviewQueueItemSchema>;

export const createdStoreSchema = z.object({ storeId: z.string(), storeNumber: z.string() });
export const createdIdSchema = z.object({ id: z.string() });
export const stockSyncSchema = z.object({
  lines: z.number().int(),
  productsChanged: z.number().int(),
});

export function fetchStore(transport: Transport, id: string, signal?: AbortSignal) {
  return transport.get(`/admin/stores/${id}`, {
    schema: storeDetailsSchema,
    ...(signal ? { signal } : {}),
  });
}

export function fetchStoreCategories(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/store-categories', {
    schema: z.array(storeCategorySchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchReviewQueue(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/stores/review-queue', {
    schema: z.array(reviewQueueItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchMerchants(
  transport: Transport,
  search: string,
  unlinked: boolean,
  signal?: AbortSignal,
) {
  return transport.get('/admin/merchants', {
    query: { unlinked, search: search || null, page: 1, pageSize: PAGE_SIZE },
    schema: pagedSchema(merchantItemSchema),
    ...(signal ? { signal } : {}),
  });
}
