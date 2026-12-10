// Uygulama kabuğunun (bulunamadı, hazırlanıyor) metinleri. Özellik metinleri
// kendi klasörlerindedir; yeni bir özellik çevirisi buraya eklenmez, kendi
// klasöründe registerTranslations() ile kaydedilir.

import { registerTranslations } from '../shared/i18n/setup';
import tr from './i18n/tr.json';
import en from './i18n/en.json';
import zh from './i18n/zh.json';

registerTranslations('app', { tr, en, zh });
