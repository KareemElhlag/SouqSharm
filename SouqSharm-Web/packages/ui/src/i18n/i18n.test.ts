import { describe, expect, it } from 'vitest';
import { createI18n } from './create-i18n';
import { detectLanguage, directionOf } from './languages';
import { keyPaths, resources } from './resources';

describe('languages', () => {
  it('sets Arabic right-to-left and English and Russian left-to-right', () => {
    expect(directionOf('ar')).toBe('rtl');
    expect(directionOf('en')).toBe('ltr');
    expect(directionOf('ru')).toBe('ltr');
  });

  it('prefers the stored choice, then the first supported browser language, then Arabic', () => {
    expect(detectLanguage({ stored: 'ru', browser: ['en-US'] })).toBe('ru');
    expect(detectLanguage({ stored: 'xx', browser: ['de-DE', 'ru-RU', 'en'] })).toBe('ru');
    expect(detectLanguage({ stored: null, browser: ['fr'] })).toBe('ar');
    expect(detectLanguage({})).toBe('ar');
  });
});

describe('translations', () => {
  const english = keyPaths(resources.en.common).sort();

  it.each(['ar', 'ru'] as const)(
    '%s has every English key (missing keys fall back to English, so list them here)',
    (code) => {
      const have = new Set(keyPaths(resources[code].common));
      const missing = english.filter((key) => !have.has(key));
      expect(missing).toEqual([]);
    },
  );

  it('has no key in ar or ru that English lacks', () => {
    const known = new Set(english);
    for (const code of ['ar', 'ru'] as const) {
      expect(keyPaths(resources[code].common).filter((key) => !known.has(key))).toEqual([]);
    }
  });

  it('falls back to English for a key that only English has', () => {
    const instance = createI18n('ru');
    instance.addResource('en', 'common', 'only.english', 'English text');
    expect(instance.t('only.english')).toBe('English text');
  });

  it('translates with interpolation', () => {
    expect(createI18n('ar').t('state.loading', { resource: 'المتاجر' })).toBe('جارٍ تحميل المتاجر');
    expect(createI18n('en').t('state.loading', { resource: 'stores' })).toBe('Loading stores');
  });
});
