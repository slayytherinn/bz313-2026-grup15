// /kasa/adisyon/:billId · Adisyon: ürünler ve tutarlar (H4, #146). Ödemelerin listesi sonraki parçada eklenir.
// Tutarların hepsi sunucudan gelir; ön yüz hesaplamaz (docs/CONTRACT.md Bölüm 1).

import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { formatMoney } from '../../shared/api/format';
import type { Bill, BillItem } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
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
  const { bill, error, reload } = useBill(billId);

  return (
    <div className="kasa-page">
      <Link className="bill-back" to="/kasa">← {t('bill.back')}</Link>
      {error === 'notFound' && <p className="load-error" role="alert">{t('bill.notFound')}</p>}
      {error === 'failed' && (
        <div className="load-error" role="alert">
          <span>{t('bill.loadFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      {!bill && !error && <p className="pending__note">{t('bill.loading')}</p>}
      {bill && <BillDetails bill={bill} />}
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
    </>
  );
}

function ItemLine({ item }: { item: BillItem }) {
  const { i18n } = useTranslation('kasa');
  return (
    <li className="order-line">
      <span className="order-line__qty">{item.quantity}</span>
      <span className="order-line__name">{pickLocalized(item.productName, i18n.language)}</span>
      <span>{formatMoney(item.lineTotal)}</span>
    </li>
  );
}
