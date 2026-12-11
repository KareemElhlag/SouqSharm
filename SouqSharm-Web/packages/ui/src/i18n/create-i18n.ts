import { createInstance, type i18n } from 'i18next';
import { initReactI18next } from 'react-i18next';
import { resources } from './resources';
import { defaultLanguage, type Language } from './languages';

/**
 * One i18next instance per app. A key missing in ar or ru falls back to English, never to the key itself.
 * The i18n.test file lists the keys that are missing, so a gap is visible instead of silent.
 */
export function createI18n(language: Language = defaultLanguage): i18n {
  const instance = createInstance();
  void instance.use(initReactI18next).init({
    resources,
    lng: language,
    fallbackLng: 'en',
    defaultNS: 'common',
    ns: ['common'],
    interpolation: { escapeValue: false },
    initAsync: false,
    returnNull: false,
  });
  return instance;
}
