// /kasa · Onay bekleyen siparişler (H5, #127).
// Onay/ret düğmeleri H3, düzeltme H10 göreviyle aynı karta eklenir.

import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import type { Order } from '../../shared/contract';
import { OrderItems } from './OrderItems';
import { usePendingOrders } from './usePendingOrders';
import './kasa.css';
import './translations';

export function KasaPage() {
  const { t } = useTranslation('kasa');
  const { orders, online, failed, reload } = usePendingOrders();
  const now = useNow();

  return (
    <main className="kasa-page">
      <section className="pending">
        <h1 className="pending__title">
          {t('pendingTitle')}
          {orders && <span className="pending__count">{orders.length}</span>}
        </h1>
        <p className={`connection connection--${online ? 'online' : 'reconnecting'}`} role="status">
          {online !== null && t(online ? 'online' : 'reconnecting')}
        </p>
        {failed && (
          <div className="load-error" role="alert">
            <span>{t(orders ? 'reloadFailed' : 'loadFailed')}</span>
            <button type="button" onClick={reload}>{t('retry')}</button>
          </div>
        )}
        {!orders && !failed && <p className="pending__note">{t('loading')}</p>}
        {orders?.length === 0 && <p className="pending__note">{t('empty')}</p>}
        {orders && orders.length > 0 && (
          <ul className="order-list">
            {orders.map((order) => (
              <li key={order.id}>
                <OrderCard order={order} now={now} />
              </li>
            ))}
          </ul>
        )}
      </section>
    </main>
  );
}

/** "… dk önce" yazısı için şimdiki zaman; yarım dakikada bir yenilenir. */
function useNow(): number {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 30_000);
    return () => clearInterval(timer);
  }, []);
  return now;
}

function OrderCard({ order, now }: { order: Order; now: number }) {
  const minutes = Math.max(0, Math.floor((now - Date.parse(order.createdAt)) / 60_000));
  const { t } = useTranslation('kasa');

  return (
    <article className="order-card" aria-label={t('table', { no: order.tableNo })}>
      <header className="order-card__head">
        <h2>{t('table', { no: order.tableNo })}</h2>
        <span className="order-card__no">{formatOrderNo(order.id)}</span>
        <time className="order-card__time" dateTime={order.createdAt}>{formatTime(order.createdAt)}</time>
        <span className="order-card__ago">{t('minutesAgo', { count: minutes })}</span>
      </header>
      <p className="order-card__status">{t(`status.${order.status}`)}</p>
      <OrderItems order={order} />
      <footer className="order-card__total">
        <span>{t('total')}</span>
        <strong>{formatMoney(order.total)}</strong>
      </footer>
    </article>
  );
}
