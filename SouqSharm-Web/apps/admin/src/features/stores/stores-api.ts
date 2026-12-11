import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';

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
