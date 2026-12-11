export const languages = ['ar', 'en', 'ru'] as const;
export type Language = (typeof languages)[number];
export type Direction = 'rtl' | 'ltr';

export const defaultLanguage: Language = 'ar';
export const storageKey = 'ss_lang';

export function directionOf(language: Language): Direction {
  return language === 'ar' ? 'rtl' : 'ltr';
}

export function isLanguage(value: unknown): value is Language {
  return typeof value === 'string' && (languages as readonly string[]).includes(value);
}

/** Stored choice first, then the browser's languages in order, then Arabic. */
export function detectLanguage(input: {
  stored?: string | null | undefined;
  browser?: readonly string[] | undefined;
}): Language {
  if (isLanguage(input.stored)) return input.stored;
  for (const tag of input.browser ?? []) {
    const base = tag.toLowerCase().split('-')[0];
    if (isLanguage(base)) return base;
  }
  return defaultLanguage;
}
