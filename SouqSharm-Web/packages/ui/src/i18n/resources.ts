import ar from './locales/ar/common.json';
import en from './locales/en/common.json';
import ru from './locales/ru/common.json';

export const resources = {
  ar: { common: ar },
  en: { common: en },
  ru: { common: ru },
} as const;

/** Every dotted key path of a translation file, for the "no missing keys" test. */
export function keyPaths(value: unknown, prefix = ''): string[] {
  if (typeof value !== 'object' || value === null) return [prefix];
  return Object.entries(value).flatMap(([key, child]) =>
    keyPaths(child, prefix ? `${prefix}.${key}` : key),
  );
}
