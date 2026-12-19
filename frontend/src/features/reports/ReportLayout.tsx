// Rapor ekranlarının ortak çerçevesi: gün seçme, ekranlar arası geçiş ve yükleme durumu.
// Seçilen gün adreste durur (?gun=2026-12-05); sayfa yenilenince ve geri dönünce korunur.

import { useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { businessDay, formatDay, isReportDay } from './day';
import { useSelectedDay } from './useSelectedDay';
import '../kasa/kasa.css';
import '../kasa/bill.css';
import './reports.css';
import './translations';

const PAGES = [
  { to: '/yonetim/rapor', label: 'daily.title' },
  { to: '/yonetim/iptaller', label: 'cancellations.title' },
] as const;

export function ReportLayout({ page, children }: { page: (typeof PAGES)[number]['label']; children: ReactNode }) {
  const { t } = useTranslation('reports');
  const { day, isToday } = useSelectedDay();
  return (
    <div className="kasa-page">
      <Link className="bill-back back-to-admin" to="/yonetim">← {t('back')}</Link>
      <h1 className="bill-title">{t(page)}</h1>
      <div className="report-toolbar">
        <nav className="report-nav" aria-label={t('pages')}>
          {PAGES.map(({ to, label }) => (
            <Link key={to} to={`${to}?gun=${day}`} aria-current={label === page ? 'page' : undefined}>{t(label)}</Link>
          ))}
        </nav>
        {/* Anahtarı children'ınkinden (gün) farklı olmalı; aynı olursa gün değişince eski form ekranda kalır. */}
        <DayForm key={`form ${day}`} day={day} />
      </div>
      <h2 className="report-day">{formatDay(day)}{isToday && ` · ${t('today')}`}</h2>
      {children}
    </div>
  );
}

function DayForm({ day }: { day: string }) {
  const { t } = useTranslation('reports');
  const [, setParams] = useSearchParams();
  const [text, setText] = useState(day);
  const [invalid, setInvalid] = useState(false);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const valid = isReportDay(text, businessDay(new Date()));
    setInvalid(!valid);
    if (valid) setParams({ gun: text });
  }

  return (
    <form className="report-form" onSubmit={handleSubmit} noValidate>
      <label>
        {t('day')}
        <input type="date" value={text} onChange={(event) => setText(event.target.value)} />
      </label>
      <button type="submit">{t('show')}</button>
      <small>{t('dayNote')}</small>
      {invalid && <p className="order-actions__error" role="alert">{t('invalidDay')}</p>}
    </form>
  );
}

/** Yükleniyor yazısı ve hata kutusu. */
export function ReportStatus({ loaded, error, reload }: {
  loaded: boolean;
  error: 'invalidDay' | 'loadFailed' | null;
  reload: () => void;
}) {
  const { t } = useTranslation('reports');
  if (error) {
    return (
      <div className="load-error" role="alert">
        <span>{t(error === 'loadFailed' && loaded ? 'reloadFailed' : error)}</span>
        <button type="button" onClick={reload}>{t('retry')}</button>
      </div>
    );
  }
  return loaded ? null : <p className="pending__note">{t('loading')}</p>;
}
