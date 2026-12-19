// /yonetim/iptaller · Bir iş gününde iptal edilen siparişler ve ödemeler (H16, docs/CONTRACT.md Bölüm 5.4).

import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import { getCancellations, type Cancellations, type CancelledOrder, type CancelledPayment } from './api';
import { ReportLayout, ReportStatus } from './ReportLayout';
import { useReport } from './useReport';
import { useSelectedDay } from './useSelectedDay';

export function CancellationsPage() {
  const { day } = useSelectedDay();
  return (
    <ReportLayout page="cancellations.title">
      <DayCancellations key={day} day={day} />
    </ReportLayout>
  );
}

function DayCancellations({ day }: { day: string }) {
  const { t } = useTranslation('reports');
  const { report, error, reload } = useReport(getCancellations, day);
  const empty = report?.orders.length === 0 && report.payments.length === 0;
  return (
    <>
      <ReportStatus loaded={report !== null} error={error} reload={reload} />
      {empty && <p className="pending__note">{t('cancellations.empty')}</p>}
      {report && !empty && (
        <>
          <Totals totals={report.totals} />
          <div className={`page-columns${report.orders.length === 0 || report.payments.length === 0 ? ' page-columns--single' : ''}`}>
            {report.orders.length > 0 && (
              <section className="bill-card" aria-label={t('cancellations.orders')}>
                <h2>{t('cancellations.orders')}</h2>
                <ul className="bill-lines">
                  {report.orders.map((order) => <OrderLine key={order.orderId} order={order} day={day} />)}
                </ul>
              </section>
            )}
            {report.payments.length > 0 && (
              <section className="bill-card" aria-label={t('cancellations.payments')}>
                <h2>{t('cancellations.payments')}</h2>
                <ul className="bill-lines">
                  {report.payments.map((payment) => <PaymentLine key={payment.paymentId} payment={payment} />)}
                </ul>
              </section>
            )}
          </div>
        </>
      )}
    </>
  );
}

function Totals({ totals }: { totals: Cancellations['totals'] }) {
  const { t } = useTranslation('reports');
  return (
    <section className="bill-card" aria-label={t('cancellations.totals')}>
      <h2>{t('cancellations.totals')}</h2>
      <dl className="bill-totals report-totals">
        <div>
          <dt>{t('cancellations.orderTotal', { count: totals.orderCount })}</dt>
          <dd>{formatMoney(totals.orderAmount)}</dd>
        </div>
        <div>
          <dt>{t('cancellations.paymentTotal', { count: totals.paymentCount })}</dt>
          <dd>{formatMoney(totals.paymentAmount)}</dd>
        </div>
        {/* Düzeltme kasadan para eksiltmez; iptal toplamına girmez, ayrı gösterilir. */}
        {totals.correctionCount > 0 && (
          <div>
            <dt>{t('cancellations.correctionTotal', { count: totals.correctionCount })}</dt>
            <dd>{formatMoney(totals.correctionAmount)}</dd>
          </div>
        )}
      </dl>
    </section>
  );
}

function OrderLine({ order, day }: { order: CancelledOrder; day: string }) {
  const { t } = useTranslation('reports');
  return (
    <li className="order-line" aria-label={formatOrderNo(order.orderId)}>
      <span className="order-line__name">
        {`${formatTime(order.cancelledAt)} · ${t('table', { no: order.tableNo })} · ${formatOrderNo(order.orderId)}`}
        <small>{order.items.map((item) => `${item.quantity} × ${item.name}`).join(', ')}</small>
        <small>{t('cancellations.by', { name: order.cancelledBy.fullName })}</small>
        <small>{t('cancellations.reason', { reason: order.reason })}</small>
        <Link className="report-link" to={`/yonetim/siparis/${order.orderId}/gecmis`}
          state={{ reportPath: `/yonetim/iptaller?gun=${day}` }}>
          {t('cancellations.history')}
        </Link>
      </span>
      <span>{formatMoney(order.amount)}</span>
    </li>
  );
}

function PaymentLine({ payment }: { payment: CancelledPayment }) {
  const { t } = useTranslation('reports');
  return (
    <li className="order-line" aria-label={t('cancellations.payment', { no: payment.paymentId })}>
      <span className="order-line__name">
        {`${formatTime(payment.cancelledAt)} · ${t('table', { no: payment.tableNo })} · ${t(`method.${payment.method}`)}`}
        {payment.correctedByPaymentIds.length > 0 && <small>{t('cancellations.corrected')}</small>}
        <small>{t('cancellations.by', { name: payment.cancelledBy.fullName })}</small>
        {payment.cancelApprovedBy && (
          <small>{t('cancellations.approvedBy', { name: payment.cancelApprovedBy.fullName })}</small>
        )}
        <small>{t('cancellations.reason', { reason: payment.cancelReason })}</small>
        <Link className="report-link" to={`/kasa/adisyon/${payment.billId}`}>{t('cancellations.bill')}</Link>
      </span>
      <span>{formatMoney(payment.amount)}</span>
    </li>
  );
}
