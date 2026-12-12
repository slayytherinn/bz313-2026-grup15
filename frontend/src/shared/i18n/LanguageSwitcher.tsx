// Küçük dil seçici (TR · EN · 中文). Personel ekranlarında sağ üstte durur;
// müşteri menüsü de kullanabilir (H12).

import { useTranslation } from 'react-i18next';
import { changeLanguage, LANGUAGES, type Language } from './setup';
import './LanguageSwitcher.css';

const LABELS: Record<Language, string> = { tr: 'TR', en: 'EN', zh: '中文' };

export function LanguageSwitcher({ className }: { className?: string }) {
  const { t, i18n } = useTranslation('app');
  return (
    <div className={['lang-switch', className].filter(Boolean).join(' ')} role="group" aria-label={t('language')}>
      {LANGUAGES.map((lang) => (
        <button
          key={lang}
          type="button"
          lang={lang}
          aria-pressed={i18n.language === lang}
          onClick={() => void changeLanguage(lang)}
        >
          {LABELS[lang]}
        </button>
      ))}
    </div>
  );
}
