import { createContext, useContext } from 'react';
import { defaultLanguage, directionOf, type Direction, type Language } from './languages';

export type LanguageState = {
  readonly language: Language;
  readonly direction: Direction;
  readonly setLanguage: (language: Language) => void;
};

export const LanguageContext = createContext<LanguageState>({
  language: defaultLanguage,
  direction: directionOf(defaultLanguage),
  setLanguage: () => undefined,
});

export function useLanguage(): LanguageState {
  return useContext(LanguageContext);
}
