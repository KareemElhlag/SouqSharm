import { z } from 'zod';

/** Staff permissions exactly as the backend names them (StaffPermissions). */
export const PERMISSIONS = {
  users: 'users.manage',
  staff: 'staff.manage',
  catalog: 'catalog.manage',
  stores: 'stores.manage',
  moderation: 'moderation',
  stock: 'stock.manage',
  orders: 'orders.manage',
  settings: 'settings.manage',
  audit: 'audit.read',
} as const;

export const allPermissions = Object.values(PERMISSIONS);

export const PAGE_SIZE = 20;

/** PagedList<T> as every list endpoint returns it. */
export function pagedSchema<T extends z.ZodType>(item: T) {
  return z.object({
    items: z.array(item),
    page: z.number().int(),
    pageSize: z.number().int(),
    totalCount: z.number().int(),
    totalPages: z.number().int(),
    hasPrevious: z.boolean(),
    hasNext: z.boolean(),
  });
}

export const localizedSchema = z.record(z.string(), z.string());

/** A localized text in the active language, then Arabic, then English, then any language it has. */
export function localizedName(
  name: Record<string, string> | null | undefined,
  language: string,
): string | null {
  if (!name) return null;
  for (const key of [language, 'ar', 'en', ...Object.keys(name)]) {
    const value = name[key]?.trim();
    if (value) return value;
  }
  return null;
}

export const LANGUAGES = ['ar', 'en', 'ru'] as const;
export type LanguageCode = (typeof LANGUAGES)[number];

export type Translations = Record<LanguageCode, string>;

/** Seeds the ar/en/ru editor from a localized dictionary the API returned. */
export function translationsFrom(value: Record<string, string> | null | undefined): Translations {
  return {
    ar: value?.['ar'] ?? '',
    en: value?.['en'] ?? '',
    ru: value?.['ru'] ?? '',
  };
}

/** The dictionary the API expects: only languages the staff member actually filled in. */
export function translationsPayload(value: Translations): Record<string, string> {
  const out: Record<string, string> = {};
  for (const code of LANGUAGES) {
    const text = value[code].trim();
    if (text) out[code] = text;
  }
  return out;
}

export function hasAnyTranslation(value: Translations): boolean {
  return LANGUAGES.some((code) => value[code].trim().length > 0);
}

/** StoreCapabilities flags (Stores domain): what a store may publish. */
export const CAPABILITIES = [
  { flag: 1, key: 'products' },
  { flag: 2, key: 'services' },
  { flag: 4, key: 'activities' },
  { flag: 8, key: 'trips' },
  { flag: 16, key: 'hotels' },
  { flag: 32, key: 'restaurants' },
  { flag: 64, key: 'courses' },
] as const;

export function capabilityFlags(value: number): string[] {
  return CAPABILITIES.filter((c) => (value & c.flag) === c.flag).map((c) => c.key);
}

/** Order statuses in flow order; OnHold is a pause, never a step staff can pick. */
export const ORDER_FLOW = ['Requested', 'Contacted', 'Paid', 'Shipped', 'Delivered'] as const;

/**
 * Statuses the team may move an order to from its current one, mirroring the domain rule:
 * forward only (steps may be skipped), Cancelled only before Shipped, nothing from a closed
 * or on-hold order. The API re-checks; this only keeps impossible buttons off the screen.
 */
export function nextOrderStatuses(current: string): string[] {
  const index = (ORDER_FLOW as readonly string[]).indexOf(current);
  if (index < 0 || current === 'Delivered') return [];
  const forward = ORDER_FLOW.slice(index + 1) as unknown as string[];
  return current === 'Requested' || current === 'Contacted' || current === 'Paid'
    ? [...forward, 'Cancelled']
    : forward;
}

export function formatDate(value: string, language: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  return new Intl.DateTimeFormat(language, {
    dateStyle: 'medium',
    timeStyle: 'short',
    numberingSystem: 'latn',
  }).format(date);
}

export function formatMoney(amount: number, currency: string, language: string): string {
  try {
    return new Intl.NumberFormat(language, {
      style: 'currency',
      currency,
      numberingSystem: 'latn',
    }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
}

/** Reads a 1-based page from the address; anything invalid becomes page 1. */
export function pageFromParams(params: URLSearchParams): number {
  const page = Number.parseInt(params.get('page') ?? '1', 10);
  return Number.isInteger(page) && page >= 1 ? page : 1;
}
