// Yönetim ana sayfasının metinleri.
import { registerTranslations } from '../../shared/i18n/setup';
import tr from './i18n/tr.json';
import en from './i18n/en.json';
import zh from './i18n/zh.json';

registerTranslations('admin', { tr, en, zh });
