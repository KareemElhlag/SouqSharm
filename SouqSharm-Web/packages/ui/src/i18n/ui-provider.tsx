import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { I18nextProvider } from 'react-i18next';
import { createI18n } from './create-i18n';
import {
  defaultLanguage,
  detectLanguage,
  directionOf,
  isLanguage,
  storageKey,
  type Language,
} from './languages';
import { LanguageContext } from './use-language';

function readStored(): string | null {
  try {
    return window.localStorage.getItem(storageKey);
  } catch {
    return null;
  }
}

function writeStored(language: Language): void {
  try {
    window.localStorage.setItem(storageKey, language);
  } catch {
    // Storage can be blocked (private mode). The choice then lasts for this visit only.
  }
}

/**
 * Owns the active language for one app: creates the i18n instance, keeps `<html lang dir>` in step with it and
 * remembers the choice under `ss_lang`. The server-rendered first paint uses `initialLanguage`; the stored or
 * browser language is applied after hydration so server and client markup agree.
 */
export function UiProvider({
  children,
  initialLanguage = defaultLanguage,
}: {
  children: ReactNode;
  initialLanguage?: Language;
}) {
  const [language, setLanguageState] = useState<Language>(initialLanguage);
  const i18n = useMemo(() => createI18n(initialLanguage), [initialLanguage]);

  useEffect(() => {
    const detected = detectLanguage({ stored: readStored(), browser: window.navigator.languages });
    setLanguageState(detected);
  }, []);

  useEffect(() => {
    void i18n.changeLanguage(language);
    document.documentElement.lang = language;
    document.documentElement.dir = directionOf(language);
  }, [i18n, language]);

  const value = useMemo(
    () => ({
      language,
      direction: directionOf(language),
      setLanguage: (next: Language) => {
        if (!isLanguage(next)) return;
        writeStored(next);
        setLanguageState(next);
      },
    }),
    [language],
  );

  return (
    <I18nextProvider i18n={i18n}>
      <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>
    </I18nextProvider>
  );
}
