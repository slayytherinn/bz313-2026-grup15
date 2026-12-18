// /kasa · Onay bekleyen siparişler (H5, #127) ve masalar.
// Onay, ret (H3, #142) ve düzeltme (H10) OrderActions'ta.

import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import type { Order } from '../../shared/contract';
import { canManageOrders } from '../auth/access';
import { useAuth } from '../auth/AuthProvider';
import { ConnectionBadge } from './ConnectionBadge';
import { OrderActions } from './OrderActions';
import { OrderItems } from './OrderItems';
import { PrintAlerts } from './PrintAlerts';
import { TablesPanel } from './TablesPanel';
import { usePendingOrders } from './usePendingOrders';
import { useTables } from './useTables';
import { useWaiterCalls } from './useWaiterCalls';
import { WaiterCalls } from './WaiterCalls';
import './kasa.css';
import './bill.css';
import './translations';

export function KasaPage() {
  const { t } = useTranslation('kasa');
  const { user } = useAuth();
  const tables = useTables();
  const waiterCalls = useWaiterCalls();
  const { reload: reloadTables } = tables;
  const { reload: reloadCalls } = waiterCalls;
  /** Çağrının kapanması ayrı bir olayla gelmez; çağrılar masalarla birlikte yenilenir. */
  const refresh = useCallback(() => {
    reloadTables();
    reloadCalls();
  }, [reloadTables, reloadCalls]);
  const { orders, online, failed, reload, settle } = usePendingOrders(refresh, waiterCalls.add);
  const [alreadyDecided, setAlreadyDecided] = useState<Order | null>(null);
  const now = useNow();

  /** Bağlantı kopuksa olay gelmez; kendi işlemimizden sonra masalar yine de yenilenir. */
  function handleDecided(order: Order) {
    settle(order.id);
    tables.reload();
  }

  function handleEdited() {
    reload();
    tables.reload();
  }

  function handleAlreadyDecided(order: Order) {
    handleDecided(order);
    setAlreadyDecided(order);
    reload();
  }

  function handleCallClosed(callId: number) {
    waiterCalls.settle(callId);
    refresh();
  }

  return (
    <main className="kasa-page kasa-page--home">
      <section className="pending">
        <div className="page-head">
          <h1 className="pending__title">
            {t('pendingTitle')}
            {orders && <span className="pending__count">{orders.length}</span>}
          </h1>
          <ConnectionBadge online={online} />
          <Link className="bill-back page-head__end" to="/kasa/gecmis">{t('past.title')}</Link>
        </div>
        <WaiterCalls calls={waiterCalls.calls} onClosed={handleCallClosed} />
        <PrintAlerts online={online} />
        {failed && (
          <div className="load-error" role="alert">
            <span>{t(orders ? 'reloadFailed' : 'loadFailed')}</span>
            <button type="button" onClick={reload}>{t('retry')}</button>
          </div>
        )}
        {alreadyDecided && (
          <div className="load-error load-error--notice" role="alert">
            <span>{t('alreadyDecided', { no: alreadyDecided.tableNo })}</span>
            <button type="button" onClick={() => setAlreadyDecided(null)}>{t('dismiss')}</button>
          </div>
        )}
        {!orders && !failed && <p className="pending__note">{t('loading')}</p>}
        {orders?.length === 0 && <p className="pending__note">{t('empty')}</p>}
        {orders && orders.length > 0 && (
          <ul className="order-list">
            {orders.map((order) => (
              <li key={order.id}>
                <OrderCard order={order} now={now}>
                  {user && canManageOrders(user.role) && (
                    <OrderActions
                      order={order}
                      onDecided={() => handleDecided(order)}
                      onEdited={handleEdited}
                      onAlreadyDecided={() => handleAlreadyDecided(order)}
                    />
                  )}
                </OrderCard>
              </li>
            ))}
          </ul>
        )}
      </section>
      <TablesPanel {...tables} />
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

function OrderCard({ order, now, children }: { order: Order; now: number; children: ReactNode }) {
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
      <Link className="order-card__bill" to={`/kasa/adisyon/${order.billId}`}>{t('openBill')}</Link>
      {children}
    </article>
  );
}
