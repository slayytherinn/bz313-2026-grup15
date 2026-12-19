// /yonetim/siparis/:orderId/gecmis · Onaylanmış siparişteki değişiklikler: kim, ne zaman, ne yaptı (H10).

import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useLocation, useParams } from 'react-router-dom';
import { formatMoney, formatOrderNo, formatTime } from '../../shared/api/format';
import { isApiError } from '../../shared/api/problem';
import { getOrderHistory, type OrderHistory, type OrderHistoryEntry } from './api';
import '../kasa/kasa.css';
import '../kasa/bill.css';
import './translations';

export function OrderHistoryPage() {
  const { orderId = '' } = useParams();
  // Başka siparişe geçilince önceki siparişin geçmişi ekranda kalmasın.
  return <HistoryScreen key={orderId} orderId={orderId} />;
}

function HistoryScreen({ orderId }: { orderId: string }) {
  const { t } = useTranslation('orderHistory');
  // Geçmiş, adisyondan ya da iptal listesinden açılır; geri bağlantısı geldiği yere döner.
  const { billPath, reportPath } = (useLocation().state ?? {}) as { billPath?: string; reportPath?: string };
  const [history, setHistory] = useState<OrderHistory | null>(null);
  const [error, setError] = useState<'notFound' | 'failed' | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    getOrderHistory(orderId, signal)
      .then((loaded) => {
        if (!signal.aborted) setHistory(loaded);
      })
      .catch((caught: unknown) => {
        // Sayı olmayan adreste 404 yanıtının gövdesi ve kodu yoktur; bu yüzden durum koduna bakılır.
        if (!signal.aborted) setError(isApiError(caught) && caught.status === 404 ? 'notFound' : 'failed');
      });
    return () => request.abort();
  }, [orderId, attempt]);

  function retry() {
    setError(null);
    setAttempt((n) => n + 1);
  }

  return (
    <div className="kasa-page kasa-page--narrow">
      {billPath && <Link className="bill-back" to={billPath}>← {t('back')}</Link>}
      {reportPath && <Link className="bill-back" to={reportPath}>← {t('backToReport')}</Link>}
      <h1 className="bill-title">
        {history ? t('pageTitle', { no: formatOrderNo(history.orderId) }) : t('title')}
      </h1>
      {error === 'notFound' && <p className="load-error" role="alert">{t('notFound')}</p>}
      {error === 'failed' && (
        <div className="load-error" role="alert">
          <span>{t('failed')}</span>
          <button type="button" onClick={retry}>{t('retry')}</button>
        </div>
      )}
      {!history && !error && <p className="pending__note">{t('loading')}</p>}
      {history && (
        <section className="bill-card" aria-label={t('title')}>
          {history.entries.length === 0 && <p className="pending__note">{t('empty')}</p>}
          <ul className="bill-lines">
            {history.entries.map((entry, index) => <EntryLine key={index} entry={entry} />)}
          </ul>
        </section>
      )}
    </div>
  );
}

function EntryLine({ entry }: { entry: OrderHistoryEntry }) {
  const { t } = useTranslation('orderHistory');
  const change = entry.amountChange === 0 ? '' : ` (${formatChange(entry.amountChange)})`;
  return (
    <li className="order-line">
      <span className="order-line__name">
        <span>{`${formatTime(entry.at)} · ${entry.staff.username} · ${entry.description}${change}`}</span>
        {entry.reason && <small>{t('reason', { reason: entry.reason })}</small>}
      </span>
    </li>
  );
}

/** -35 → "–35,00 TL", 35 → "+35,00 TL" */
function formatChange(amount: number): string {
  return `${amount < 0 ? '–' : '+'}${formatMoney(Math.abs(amount))}`;
}
