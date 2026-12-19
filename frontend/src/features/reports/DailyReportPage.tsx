// /yonetim/rapor · Gün sonu raporu ve günü kapatma (H15; docs/CONTRACT.md Bölüm 5.4; Bölüm 4, madde 44–46).

import { useTranslation } from 'react-i18next';
import { formatMoney, formatTime } from '../../shared/api/format';
import { getDailyReport, type DailyReport } from './api';
import { CloseDay } from './CloseDay';
import { ReportLayout, ReportStatus } from './ReportLayout';
import { useReport } from './useReport';
import { useSelectedDay } from './useSelectedDay';

export function DailyReportPage() {
  const { day, isToday } = useSelectedDay();
  return (
    <ReportLayout page="daily.title">
      <DayReport key={day} day={day} isToday={isToday} />
    </ReportLayout>
  );
}

function DayReport({ day, isToday }: { day: string; isToday: boolean }) {
  const { t } = useTranslation('reports');
  const { report, error, reload } = useReport(getDailyReport, day);
  return (
    <>
      <ReportStatus loaded={report !== null} error={error} reload={reload} />
      {report && (
        <>
          <Totals report={report} isToday={isToday} />
          <div className="page-columns page-columns--side">
            <Sales report={report} />
            {report.isClosed && report.closedAt && report.closedBy && (
              <p className="load-error load-error--notice">
                {t('close.closed', { time: formatTime(report.closedAt), name: report.closedBy.fullName })}
              </p>
            )}
            {!report.isClosed && <CloseDay day={day} isToday={isToday} onSettled={reload} />}
          </div>
        </>
      )}
    </>
  );
}

function Totals({ report, isToday }: { report: DailyReport; isToday: boolean }) {
  const { t } = useTranslation('reports');
  const { approved, rejected, cancelled } = report.orderCounts;
  return (
    <section className="bill-card" aria-label={t('daily.sales')}>
      <h2>{t('daily.sales')}</h2>
      {report.grandTotal === 0 && (
        <p className="pending__note">{t(isToday ? 'daily.noPaymentsToday' : 'daily.noPayments')}</p>
      )}
      <dl className="bill-totals report-totals">
        <div><dt>{t('daily.cash')}</dt><dd>{formatMoney(report.cashTotal)}</dd></div>
        <div><dt>{t('daily.card')}</dt><dd>{formatMoney(report.cardTotal)}</dd></div>
        <div className="bill-totals__remaining"><dt>{t('daily.total')}</dt><dd>{formatMoney(report.grandTotal)}</dd></div>
        <div><dt>{t('daily.approved')}</dt><dd>{approved}</dd></div>
        <div><dt>{t('daily.rejected')}</dt><dd>{rejected}</dd></div>
        <div><dt>{t('daily.cancelled')}</dt><dd>{cancelled}</dd></div>
      </dl>
    </section>
  );
}

function Sales({ report }: { report: DailyReport }) {
  const { t } = useTranslation('reports');
  const { topProduct, products } = report;
  return (
    <section className="bill-card" aria-label={t('daily.products')}>
      <h2>{t('daily.products')}</h2>
      {products.length === 0 && <p className="pending__note">{t('daily.noProducts')}</p>}
      {topProduct && <p>{t('daily.top', { name: topProduct.name, count: topProduct.quantity })}</p>}
      <ul className="bill-lines">
        {products.map((product) => (
          <li key={product.productId} className="order-line">
            <span className="order-line__qty">{product.quantity}</span>
            <span className="order-line__name">{product.name}</span>
            <span>{formatMoney(product.revenue)}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}
