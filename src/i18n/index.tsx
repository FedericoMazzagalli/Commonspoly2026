/**
 * i18n/index.tsx
 * Proveedor global de traducciones con detección automática, persistencia en localStorage,
 * soporte RTL para árabe, sincronización de <html lang/dir> y acceso no-React para audio/narración.
 */

import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { LanguageCode, LanguageMeta, TranslationDict } from './types';
import {
  SUPPORTED_LANGUAGES,
  LANGUAGE_META_MAP,
  isSupportedLanguage,
  detectBrowserLanguage
} from './languages';

import { es } from './locales/es';
import { en } from './locales/en';
import { LOCALE_CONTENTS, loadLocaleContent } from './content';

import i18n from 'i18next';

export type { LanguageCode, LanguageMeta, TranslationDict } from './types';
export { SUPPORTED_LANGUAGES, LANGUAGE_META_MAP, isSupportedLanguage, detectBrowserLanguage };

const STORAGE_KEY = 'commonspoly_language_v1';

export const LOCALE_DICTIONARIES: Partial<Record<LanguageCode, TranslationDict>> = {
  es,
  en
};

const pendingLocaleLoads = new Map<LanguageCode, Promise<TranslationDict>>();

export async function loadLocaleDictionary(code: LanguageCode): Promise<TranslationDict> {
  const cached = LOCALE_DICTIONARIES[code];
  const contentCached = LOCALE_CONTENTS[code];
  if (cached && contentCached) return cached;

  const existingPromise = pendingLocaleLoads.get(code);
  if (existingPromise) return existingPromise;

  const loadPromise = (async (): Promise<TranslationDict> => {
    const loadDict = async (): Promise<TranslationDict> => {
      if (cached) return cached;
      switch (code) {
        case 'es':
          return es;
        case 'en':
          return en;
        case 'fr':
          return (await import('./locales/fr')).fr;
        case 'pt':
          return (await import('./locales/pt')).pt;
        case 'it':
          return (await import('./locales/it')).it;
        case 'de':
          return (await import('./locales/de')).de;
        case 'ca':
          return (await import('./locales/ca')).ca;
        case 'gl':
          return (await import('./locales/gl')).gl;
        case 'eu':
          return (await import('./locales/eu')).eu;
        case 'nl':
          return (await import('./locales/nl')).nl;
        case 'pl':
          return (await import('./locales/pl')).pl;
        case 'ru':
          return (await import('./locales/ru')).ru;
        case 'ja':
          return (await import('./locales/ja')).ja;
        case 'ko':
          return (await import('./locales/ko')).ko;
        case 'zh':
          return (await import('./locales/zh')).zh;
        case 'ar':
          return (await import('./locales/ar')).ar;
        case 'hi':
          return (await import('./locales/hi')).hi;
        default:
          return es;
      }
    };

    const [loaded] = await Promise.all([loadDict(), loadLocaleContent(code)]);

    LOCALE_DICTIONARIES[code] = loaded;
    if (i18n.isInitialized && !i18n.hasResourceBundle(code, 'translation')) {
      i18n.addResourceBundle(code, 'translation', loaded, true, true);
    }
    return loaded;
  })().finally(() => {
    pendingLocaleLoads.delete(code);
  });

  pendingLocaleLoads.set(code, loadPromise);
  return loadPromise;
}

export async function loadAllLocaleDictionaries(): Promise<Record<LanguageCode, TranslationDict>> {
  await Promise.all(SUPPORTED_LANGUAGES.map((meta) => loadLocaleDictionary(meta.code)));
  return LOCALE_DICTIONARIES as Record<LanguageCode, TranslationDict>;
}

function readInitialLanguage(): LanguageCode {
  try {
    if (typeof window !== 'undefined' && window.localStorage) {
      const saved = window.localStorage.getItem(STORAGE_KEY);
      if (saved && isSupportedLanguage(saved)) {
        return saved;
      }
    }
  } catch {
    // Ignore storage read errors in restricted contexts
  }
  return detectBrowserLanguage();
}

let activeGlobalLanguage: LanguageCode = readInitialLanguage();

function syncDocumentLanguage(code: LanguageCode): void {
  if (typeof document === 'undefined') return;
  const meta = LANGUAGE_META_MAP[code] ?? LANGUAGE_META_MAP.es;
  document.documentElement.lang = meta.bcp47;
  document.documentElement.dir = meta.dir;
  if (typeof window !== 'undefined' && typeof window.dispatchEvent === 'function') {
    window.dispatchEvent(
      new CustomEvent('commonspoly:language-changed', { detail: { code, bcp47: meta.bcp47 } })
    );
  }
}

export function getCurrentLanguage(): LanguageCode {
  return activeGlobalLanguage;
}

export function getCurrentLanguageMeta(): LanguageMeta {
  return LANGUAGE_META_MAP[activeGlobalLanguage] ?? LANGUAGE_META_MAP.es;
}

export function getCurrentDict(): TranslationDict {
  return LOCALE_DICTIONARIES[activeGlobalLanguage] ?? es;
}

interface I18nContextValue {
  language: LanguageCode;
  languageMeta: LanguageMeta;
  setLanguage: (code: LanguageCode) => void;
  t: TranslationDict;
  dict: TranslationDict;
  languages: LanguageMeta[];
  formatNumber: (value: number, options?: Intl.NumberFormatOptions) => string;
  formatDate: (date: Date | number | string, options?: Intl.DateTimeFormatOptions) => string;
}

const I18nContext = createContext<I18nContextValue | null>(null);

export const LanguageProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [language, setLanguageState] = useState<LanguageCode>(() => {
    const initial = readInitialLanguage();
    activeGlobalLanguage = initial;
    syncDocumentLanguage(initial);
    return initial;
  });
  const [loadedRevision, setLoadedRevision] = useState(0);

  useEffect(() => {
    let cancelled = false;
    activeGlobalLanguage = language;
    syncDocumentLanguage(language);

    const applyLocaleSync = () => {
      if (cancelled) return;
      if (i18n.isInitialized && i18n.language !== language) {
        void i18n.changeLanguage(language);
      }
    };

    if (!LOCALE_DICTIONARIES[language] || !LOCALE_CONTENTS[language]) {
      void loadLocaleDictionary(language).then(() => {
        if (!cancelled) {
          setLoadedRevision((rev) => rev + 1);
          applyLocaleSync();
        }
      });
    } else {
      applyLocaleSync();
    }

    try {
      if (typeof window !== 'undefined' && window.localStorage) {
        window.localStorage.setItem(STORAGE_KEY, language);
      }
    } catch {
      // Ignore storage write errors
    }

    return () => {
      cancelled = true;
    };
  }, [language]);

  const setLanguage = useCallback((code: LanguageCode) => {
    if (!isSupportedLanguage(code)) return;
    activeGlobalLanguage = code;
    syncDocumentLanguage(code);
    if (!LOCALE_DICTIONARIES[code] || !LOCALE_CONTENTS[code]) {
      void loadLocaleDictionary(code).then(() => {
        setLoadedRevision((rev) => rev + 1);
        if (i18n.isInitialized) {
          void i18n.changeLanguage(code);
        }
      });
    }
    setLanguageState(code);
  }, []);

  const languageMeta = LANGUAGE_META_MAP[language] ?? LANGUAGE_META_MAP.es;
  const dict = useMemo(
    () => LOCALE_DICTIONARIES[language] ?? en ?? es,
    [language, loadedRevision]
  );

  const formatNumber = useCallback(
    (value: number, options?: Intl.NumberFormatOptions) => {
      try {
        return new Intl.NumberFormat(languageMeta.bcp47, options).format(value);
      } catch {
        return String(value);
      }
    },
    [languageMeta.bcp47]
  );

  const formatDate = useCallback(
    (date: Date | number | string, options?: Intl.DateTimeFormatOptions) => {
      try {
        const d = date instanceof Date ? date : new Date(date);
        return new Intl.DateTimeFormat(languageMeta.bcp47, options).format(d);
      } catch {
        return String(date);
      }
    },
    [languageMeta.bcp47]
  );

  const value = useMemo<I18nContextValue>(
    () => ({
      language,
      languageMeta,
      setLanguage,
      t: dict,
      dict,
      languages: SUPPORTED_LANGUAGES,
      formatNumber,
      formatDate
    }),
    [language, languageMeta, setLanguage, dict, formatNumber, formatDate]
  );

  return <I18nContext.Provider value={value}>{children}</I18nContext.Provider>;
};

export function useI18n(): I18nContextValue {
  const ctx = useContext(I18nContext);
  if (ctx) return ctx;

  // Fallback seguro si se invoca fuera de LanguageProvider
  const fallbackCode = getCurrentLanguage();
  const fallbackMeta = LANGUAGE_META_MAP[fallbackCode] ?? LANGUAGE_META_MAP.es;
  const fallbackDict = LOCALE_DICTIONARIES[fallbackCode] ?? es;
  return {
    language: fallbackCode,
    languageMeta: fallbackMeta,
    setLanguage: (code: LanguageCode) => {
      activeGlobalLanguage = code;
      syncDocumentLanguage(code);
      if (!LOCALE_DICTIONARIES[code]) {
        void loadLocaleDictionary(code);
      }
    },
    t: fallbackDict,
    dict: fallbackDict,
    languages: SUPPORTED_LANGUAGES,
    formatNumber: (v, opts) => new Intl.NumberFormat(fallbackMeta.bcp47, opts).format(v),
    formatDate: (d, opts) =>
      new Intl.DateTimeFormat(fallbackMeta.bcp47, opts).format(d instanceof Date ? d : new Date(d))
  };
}
