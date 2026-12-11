import { z } from 'zod';

export const PAGE_SIZE = 20;

/** PagedList<T> as every list endpoint returns it (same shape as the Admin dashboard). */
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

/** StoreCapabilities flags (Stores domain): what a store may publish. Read-only for the owner. */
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

/** Features are edited one per line; blank lines never reach the API. */
export function featuresFromText(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean);
}

export function featuresToText(
  features: readonly Record<string, string>[],
  sourceLanguage: string,
): string {
  return features
    .map((feature) => localizedName(feature, sourceLanguage) ?? '')
    .filter(Boolean)
    .join('\n');
}

/**
 * An offer's dates are edited as local date-time inputs and sent as UTC instants.
 * Returns null for an empty or invalid value so the form can refuse to submit.
 */
export function toUtcIso(localValue: string): string | null {
  if (!localValue) return null;
  const date = new Date(localValue);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}

/** The inverse for seeding a date-time input from an API instant (local wall clock). */
export function toLocalInput(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/** A number field's text as a finite number, or null when it is not one yet. */
export function parseNumber(text: string): number | null {
  if (!text.trim()) return null;
  const value = Number(text);
  return Number.isFinite(value) ? value : null;
}

export function parseInteger(text: string): number | null {
  const value = parseNumber(text);
  return value !== null && Number.isInteger(value) ? value : null;
}
