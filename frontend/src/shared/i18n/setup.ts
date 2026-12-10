// Çoklu dil altyapısı (H12; docs/CONTRACT.md Bölüm 1 "Çok dilli metin").
// Her özellik kendi çeviri dosyalarını tutar: features/<özellik>/i18n/{tr,en,zh}.json
// ve bunları registerTranslations() ile kendi ad alanı (namespace) altında kaydeder.
// Ortak tek bir çeviri dosyası yoktur (AGENTS.md Bölüm 4, "Arayüz metinleri").
// Ürün adları gibi menü içeriği çevirileri buradan değil, sunucudan gelir (LocalizedText).

import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';

export const LANGUAGES = ['tr', 'en', 'zh'] as const;
export type Language = (typeof LANGUAGES)[number];

const STORAGE_KEY = 'kroren.lang';

type Messages = Record<string, unknown>;
export type TranslationSet = Partial<Record<Language, Messages>> & { tr: Messages };

export function isLanguage(value: unknown): value is Language {
  return typeof value === 'string' && (LANGUAGES as readonly string[]).includes(value);
}

function storedLanguage(): Language {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return isLanguage(value) ? value : 'tr';
  } catch {
    return 'tr';
  }
}

void i18n.use(initReactI18next).init({
  lng: storedLanguage(),
  fallbackLng: 'tr',
  supportedLngs: [...LANGUAGES],
  ns: [],
  resources: {},
  interpolation: { escapeValue: false },
  returnNull: false,
});

/** Bir özelliğin çevirilerini kendi ad alanı altında kaydeder. */
export function registerTranslations(namespace: string, set: TranslationSet): void {
  for (const lang of LANGUAGES) {
    const messages = set[lang];
    if (messages) i18n.addResourceBundle(lang, namespace, messages, true, true);
  }
}

export async function changeLanguage(lang: Language): Promise<void> {
  try {
    localStorage.setItem(STORAGE_KEY, lang);
  } catch {
    // Gizli sekmede localStorage kapalı olabilir; dil yine değişir.
  }
  await i18n.changeLanguage(lang);
  document.documentElement.lang = lang;
}

export default i18n;
