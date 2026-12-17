// /kasa/gecmis · Geçmiş siparişler: bir iş gününün siparişleri, istenirse tek masanın (docs/CONTRACT.md Bölüm 5.3).
// Adisyon kapanınca masa boş görünür; kapanmış adisyona (ör. yanlış ödemeyi düzeltmek için) buradan ulaşılır.
// Gün ve masa adreste durur (?gun=2026-12-05&masa=7); adisyondan dönünce korunur.

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import type { Order } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { businessDay, formatDay, isReportDay } from '../reports/day';
import { useReport } from '../reports/useReport';
import { useSelectedDay } from '../reports/useSelectedDay';
import { getOrdersBy } from './api';
import './kasa.css';
import './bill.css';
import '../reports/reports.css';
import './translations';

/** Masa numarası 1–999 (Bölüm 1.3). */
const TABLE_NO = /^[1-9]\d{0,2}$/;

export function PastOrdersPage() {
  const { t } = useTranslation('kasa');
  const [params] = useSearchParams();
  const { day, isToday } = useSelectedDay();
  const asked = params.get('masa') ?? '';
  const table = TABLE_NO.test(asked) ? asked : '';
  const path = `/kasa/gecmis?gun=${day}${table && `&masa=${table}`}`;

  return (
    <div className="kasa-page">
      <Link className="bill-back" to="/kasa">← {t('bill.back')}</Link>
      <h1 className="bill-title">{t('past.title')}</h1>
      {/* Anahtarı listeninkinden farklı olmalı; aynı olursa süzgeç değişince eski form ekranda kalır. */}
      <FilterForm key={`form ${path}`} day={day} table={table} />
      <h2 className="report-day">
        {formatDay(day)}{isToday && ` · ${t('past.today')}`}{table && ` · ${t('table', { no: table })}`}
      </h2>
      {/* Süzgeç değişince önceki liste ekranda kalmasın. */}
      <OrderList key={path} query={`date=${day}${table && `&tableNo=${table}`}`} path={path} />
    </div>
  );
}

function FilterForm({ day, table }: { day: string; table: string }) {
  const { t } = useTranslation('kasa');
  const [, setParams] = useSearchParams();
  const [dayText, setDayText] = useState(day);
  const [tableText, setTableText] = useState(table);
  const [error, setError] = useState<'past.invalidDay' | 'past.invalidTable' | null>(null);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const masa = tableText.trim();
    if (!isReportDay(dayText, businessDay(new Date()))) return setError('past.invalidDay');
    if (masa && !TABLE_NO.test(masa)) return setError('past.invalidTable');
    setError(null);
    setParams(masa ? { gun: dayText, masa } : { gun: dayText });
  }

  return (
    <form className="report-form" onSubmit={handleSubmit} noValidate>
      <label>
        {t('past.day')}
        <input type="date" value={dayText} onChange={(event) => setDayText(event.target.value)} />
      </label>
      <label>
        {t('past.tableNo')}
        <input inputMode="numeric" size={4} value={tableText} onChange={(event) => setTableText(event.target.value)} />
      </label>
      <button type="submit">{t('past.show')}</button>
      <small>{t('past.note')}</small>
      {error && <p className="order-actions__error" role="alert">{t(error)}</p>}
    </form>
  );
}

function OrderList({ query, path }: { query: string; path: string }) {
  const { t } = useTranslation('kasa');
  const { report: orders, error, reload } = useReport(getOrdersBy, query);

  if (error) {
    return (
      <div className="load-error" role="alert">
        <span>{t('loadFailed')}</span>
        <button type="button" onClick={reload}>{t('retry')}</button>
      </div>
    );
  }
  if (!orders) return <p className="pending__note">{t('loading')}</p>;
  if (orders.length === 0) return <p className="pending__note">{t('past.empty')}</p>;
  return (
    <section className="bill-card" aria-label={t('past.title')}>
      <ul className="bill-lines">
        {orders.map((order) => <PastOrder key={order.id} order={order} path={path} />)}
      </ul>
    </section>
  );
}

function PastOrder({ order, path }: { order: Order; path: string }) {
  const { t, i18n } = useTranslation('kasa');
  const active = order.items.filter((item) => !item.isCancelled);
  const items = active.length > 0 ? active : order.items;
  // Aktarılan satırın adisyonu hedef masanınkidir; ödemesi de oradadır.
  const billIds = [...new Set(items.map((item) => item.billId))];

  return (
    <li className="order-line past-order" aria-label={formatOrderNo(order.id)}>
      <span className="order-line__name">
        {`${formatTime(order.createdAt)} · ${t('table', { no: order.tableNo })} · ${formatOrderNo(order.id)}`}
        <small>{items.map((item) => `${item.quantity} × ${pickLocalized(item.productName, i18n.language)}`).join(', ')}</small>
      </span>
      <small className={`past-order__status past-order__status--${order.status.toLowerCase()}`}>{t(`status.${order.status}`)}</small>
      <span className="past-order__links">
        {billIds.map((billId) => (
          <Link key={billId} className="report-link" to={`/kasa/adisyon/${billId}`} state={{ listPath: path }}>
            {t(billId === order.billId ? 'openBill' : 'past.transferredBill')}
          </Link>
        ))}
      </span>
      <span>{formatMoney(order.total)}</span>
    </li>
  );
}
