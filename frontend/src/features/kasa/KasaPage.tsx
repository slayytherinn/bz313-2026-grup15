// /kasa · Onay bekleyen siparişler (H5, #127).
// Canlı bağlantı (AC1) ve yeniden bağlanma (AC2) sonraki parçalarda eklenir.

import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import type { Order } from '../../shared/contract';
import { getPendingOrders } from './api';
import './kasa.css';
import './translations';

export function KasaPage() {
  const { t } = useTranslation('kasa');
  const [orders, setOrders] = useState<Order[] | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    getPendingOrders(controller.signal)
      .then(setOrders)
      .catch(() => {}); // Yükleniyor ve hata durumları yeniden bağlanma parçasında (AC2) gelir.
    return () => controller.abort();
  }, []);

  return (
    <main className="kasa-page">
      <section className="pending">
        <h1 className="pending__title">{t('pendingTitle')}</h1>
        {orders?.length === 0 && <p className="pending__note">{t('empty')}</p>}
        {orders && orders.length > 0 && (
          <ul className="order-list">
            {orders.map((order) => (
              <li key={order.id}>
                <OrderCard order={order} />
              </li>
            ))}
          </ul>
        )}
      </section>
    </main>
  );
}

function OrderCard({ order }: { order: Order }) {
  const { t } = useTranslation('kasa');

  return (
    <article className="order-card" aria-label={t('table', { no: order.tableNo })}>
      <header className="order-card__head">
        <h2>{t('table', { no: order.tableNo })}</h2>
        <span className="order-card__no">{formatOrderNo(order.id)}</span>
        <time className="order-card__time" dateTime={order.createdAt}>{formatTime(order.createdAt)}</time>
      </header>
      <p className="order-card__status">{t(`status.${order.status}`)}</p>
      <footer className="order-card__total">
        <span>{t('total')}</span>
        <strong>{formatMoney(order.total)}</strong>
      </footer>
    </article>
  );
}
