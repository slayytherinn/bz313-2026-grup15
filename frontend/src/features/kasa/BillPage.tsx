// /kasa/adisyon/:billId · Adisyon: ürünler, tutarlar ve ödemeler (H4, #146).
// Tutarların hepsi sunucudan gelir; ön yüz hesaplamaz (docs/CONTRACT.md Bölüm 1).

import { useTranslation } from 'react-i18next';
import { Link, useLocation, useParams } from 'react-router-dom';
import { formatMoney } from '../../shared/api/format';
import type { Bill, BillItem } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { canAccess, canManageOrders, canTakePayment, canTransfer } from '../auth/access';
import { useAuth } from '../auth/AuthProvider';
import { OrderHistoryLinks } from '../orderHistory/OrderHistoryLinks';
import { BillOrders } from './BillOrders';
import { BillPayments } from './BillPayments';
import { ConnectionBadge } from './ConnectionBadge';
import { PaymentPanel } from './PaymentPanel';
import { PrintAlerts } from './PrintAlerts';
import { TransferPanel } from './TransferPanel';
import { useBill } from './useBill';
import './kasa.css';
import './bill.css';
import './translations';

export function BillPage() {
  const { billId = '' } = useParams();
  // Başka adisyona geçilince önceki adisyonun bilgileri ekranda kalmasın.
  return <BillScreen key={billId} billId={billId} />;
}

function BillScreen({ billId }: { billId: string }) {
  const { t } = useTranslation('kasa');
  const { user } = useAuth();
  const { bill, error, online, reload, show } = useBill(billId);
  // Geçmiş siparişlerden açıldıysa aynı listeye dönülür.
  const { listPath } = (useLocation().state ?? {}) as { listPath?: string };

  return (
    <div className="kasa-page">
      <div className="page-head">
        <Link className="bill-back" to={listPath ?? '/kasa'}>← {t(listPath ? 'past.title' : 'bill.back')}</Link>
        <span className="page-head__end"><ConnectionBadge online={online} /></span>
      </div>
      <PrintAlerts online={online} />
      {error === 'notFound' && <p className="load-error" role="alert">{t('bill.notFound')}</p>}
      {error === 'failed' && (
        <div className="load-error" role="alert">
          <span>{t(bill ? 'bill.reloadFailed' : 'bill.loadFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      {!bill && !error && <p className="pending__note">{t('bill.loading')}</p>}
      {bill && <BillHeader bill={bill} />}
      {bill && user && (
        <div className="bill-layout">
          <BillDetails bill={bill} />
          <div className="bill-layout__side">
            {canTakePayment(user.role) && <PaymentPanel bill={bill} onRecorded={show} onStale={reload} />}
            <BillPayments bill={bill} role={user.role} onChanged={show} onStale={reload} />
            {canTransfer(user.role) && <TransferPanel bill={bill} onTransferred={show} onStale={reload} />}
          </div>
          <div>
            {canManageOrders(user.role) && <BillOrders bill={bill} onChanged={reload} />}
            {canAccess('yonetim', user.role) && <OrderHistoryLinks bill={bill} />}
          </div>
        </div>
      )}
    </div>
  );
}

function BillHeader({ bill }: { bill: Bill }) {
  const { t } = useTranslation('kasa');
  return (
    <>
      <h1 className="bill-title">
        {t('bill.title', { no: bill.tableNo })}
        <span className={`bill-status bill-status--${bill.status.toLowerCase()}`}>{t(`bill.status.${bill.status}`)}</span>
      </h1>
      {bill.pendingOrders.length > 0 && (
        <p className="load-error load-error--notice">{t('bill.pending', { count: bill.pendingOrders.length })}</p>
      )}
    </>
  );
}

function BillDetails({ bill }: { bill: Bill }) {
  const { t } = useTranslation('kasa');
  return (
    <section className="bill-card" aria-label={t('bill.items')}>
      <h2>{t('bill.items')}</h2>
      {bill.items.length === 0 && <p className="pending__note">{t('bill.noItems')}</p>}
      <ul className="bill-lines">
        {bill.items.map((item) => <ItemLine key={item.orderItemId} item={item} />)}
      </ul>
      <dl className="bill-totals">
        <div><dt>{t('bill.total')}</dt><dd>{formatMoney(bill.total)}</dd></div>
        <div><dt>{t('bill.paid')}</dt><dd>{formatMoney(bill.paid)}</dd></div>
        <div className="bill-totals__remaining">
          <dt>{t('bill.remaining')}</dt><dd>{formatMoney(bill.remaining)}</dd>
        </div>
      </dl>
    </section>
  );
}

function ItemLine({ item }: { item: BillItem }) {
  const { t, i18n } = useTranslation('kasa');
  return (
    <li className="order-line">
      <span className="order-line__qty">{item.quantity}</span>
      <span className="order-line__name">
        {pickLocalized(item.productName, i18n.language)}
        {item.paidQuantity > 0 && <small>{t('bill.paidQuantity', { count: item.paidQuantity })}</small>}
        {item.transferredFromTableNo !== null && (
          <small>{t('bill.transferredFrom', { no: item.transferredFromTableNo })}</small>
        )}
      </span>
      <span>{formatMoney(item.lineTotal)}</span>
    </li>
  );
}
