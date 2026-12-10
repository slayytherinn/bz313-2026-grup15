// Sunucudan gelen çok dilli metin: { "tr": "...", "en": "...", "zh": "..." }.
// `tr` zorunlu; seçilen dil boşsa Türkçesi gösterilir (H12 olumsuz yol ölçütü).

import type { Language } from './setup';

export type LocalizedText = { tr: string } & Partial<Record<Exclude<Language, 'tr'>, string>>;

export function pickLocalized(text: LocalizedText, lang: string): string {
  const value = (text as Record<string, string | undefined>)[lang];
  return value && value.trim() !== '' ? value : text.tr;
}
