// /kasa/adisyon/:billId · Adisyon: ürünler, tutarlar ve ödemeler (H4, #146).
// Tutarların hepsi sunucudan gelir; ön yüz hesaplamaz (docs/CONTRACT.md Bölüm 1).

import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { formatMoney, formatTime } from '../../shared/api/format';
import type { Bill, BillItem, Payment } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { canAccess, canManageOrders, canTakePayment } from '../auth/access';
import { useAuth } from '../auth/AuthProvider';
import { OrderHistoryLinks } from '../orderHistory/OrderHistoryLinks';
import { BillOrders } from './BillOrders';
import { ConnectionBadge } from './ConnectionBadge';
import { PaymentPanel } from './PaymentPanel';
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

  return (
    <div className="kasa-page">
      <Link className="bill-back" to="/kasa">← {t('bill.back')}</Link>
      <ConnectionBadge online={online} />
      {error === 'notFound' && <p className="load-error" role="alert">{t('bill.notFound')}</p>}
      {error === 'failed' && (
        <div className="load-error" role="alert">
          <span>{t(bill ? 'bill.reloadFailed' : 'bill.loadFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      {!bill && !error && <p className="pending__note">{t('bill.loading')}</p>}
      {bill && <BillDetails bill={bill} />}
      {bill && user && canTakePayment(user.role) && <PaymentPanel bill={bill} onRecorded={show} onStale={reload} />}
      {bill && user && canManageOrders(user.role) && <BillOrders bill={bill} onChanged={reload} />}
      {bill && user && canAccess('yonetim', user.role) && <OrderHistoryLinks bill={bill} />}
    </div>
  );
}

function BillDetails({ bill }: { bill: Bill }) {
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
      <section className="bill-card" aria-label={t('bill.payments')}>
        <h2>{t('bill.payments')}</h2>
        {bill.payments.length === 0 && <p className="pending__note">{t('bill.noPayments')}</p>}
        <ul className="bill-lines">
          {bill.payments.map((payment) => <PaymentLine key={payment.id} payment={payment} />)}
        </ul>
      </section>
    </>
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

/** İptal edilen ödeme silinmez: üstü çizili ve nedeniyle listede kalır (Bölüm 4, madde 36). */
function PaymentLine({ payment }: { payment: Payment }) {
  const { t } = useTranslation('kasa');
  const cancelled = payment.cancelledAt !== null;
  return (
    <li className={cancelled ? 'order-line order-line--cancelled' : 'order-line'}>
      <span className="order-line__name">{t(`bill.method.${payment.method}`)}</span>
      <span className="bill-payment__info">
        {formatTime(payment.recordedAt)} · {payment.recordedBy.fullName}
        {cancelled && <small>{t('bill.cancelled', { reason: payment.cancelReason })}</small>}
      </span>
      <span>{cancelled ? <s>{formatMoney(payment.amount)}</s> : formatMoney(payment.amount)}</span>
    </li>
  );
}
