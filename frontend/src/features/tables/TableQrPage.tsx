// /yonetim/masalar/:tableId/qr · Masanın QR kodu: gösterme, yazdırma ve yenileme (docs/CONTRACT.md Bölüm 1; madde 17).

import { useEffect, useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { isApiError } from '../../shared/api/problem';
import { getTableQr, renewTableQr, type TableQr } from './api';
import { tableErrorKey } from './tableError';
import '../kasa/kasa.css';
import '../kasa/bill.css';
import './tablesAdmin.css';
import './translations';

export function TableQrPage() {
  const { tableId = '' } = useParams();
  // Başka masaya geçilince önceki masanın QR'ı ekranda kalmasın.
  return <QrScreen key={tableId} tableId={tableId} />;
}

function QrScreen({ tableId }: { tableId: string }) {
  const { t } = useTranslation('tables');
  const [qr, setQr] = useState<TableQr | null>(null);
  const [loadError, setLoadError] = useState<'notFound' | 'failed' | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [renewed, setRenewed] = useState(false);
  const [error, setError] = useState<ReturnType<typeof tableErrorKey> | null>(null);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    getTableQr(tableId, signal)
      .then((loaded) => {
        if (!signal.aborted) setQr(loaded);
      })
      .catch((caught: unknown) => {
        // Sayı olmayan adreste 404 yanıtının gövdesi ve kodu yoktur; bu yüzden durum koduna bakılır.
        if (!signal.aborted) setLoadError(isApiError(caught) && caught.status === 404 ? 'notFound' : 'failed');
      });
    return () => request.abort();
  }, [tableId, attempt]);

  function reload() {
    setQr(null); // Yenileme gerçekleşmiş olabilir: eski QR ekranda kalıp yazdırılmasın.
    setLoadError(null);
    setAttempt((count) => count + 1);
  }

  async function renew() {
    setBusy(true);
    setError(null);
    setRenewed(false);
    try {
      setQr(await renewTableQr(tableId));
      setRenewed(true);
    } catch (caught) {
      setError(tableErrorKey(caught));
      reload();
    } finally {
      setBusy(false);
      setConfirming(false);
    }
  }

  return (
    <div className="kasa-page">
      <Link className="bill-back no-print" to="/yonetim/masalar">← {t('title')}</Link>
      {error && <p className="load-error no-print" role="alert">{t(error)}</p>}
      {loadError === 'notFound' && <p className="load-error" role="alert">{t('error.notFound')}</p>}
      {loadError === 'failed' && (
        <div className="load-error" role="alert">
          <span>{t('qrFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      {!qr && !loadError && <p className="pending__note">{t('qrLoading')}</p>}
      {qr && (
        <>
          <section className="bill-card table-qr" aria-label={t('qr')}>
            <h1>{t('table', { no: qr.tableNo })}</h1>
            <QRCodeSVG value={qr.qrUrl} size={260} level="M" marginSize={4} title={t('qrTitle', { no: qr.tableNo })} />
            <p>{t('scan')}</p>
            <small className="no-print">{qr.qrUrl}</small>
          </section>
          {renewed && <p className="load-error load-error--notice no-print" role="status">{t('renewed')}</p>}
          <div className="order-actions no-print">
            {confirming ? (
              <>
                <p>{t('renewWarning')}</p>
                <div className="order-actions__row">
                  <button type="button" className="order-actions__reject" disabled={busy} onClick={renew}>
                    {t('renewConfirm')}
                  </button>
                  <button type="button" disabled={busy} onClick={() => setConfirming(false)}>{t('cancel')}</button>
                </div>
              </>
            ) : (
              <div className="order-actions__row">
                <button type="button" className="order-actions__approve" onClick={() => window.print()}>{t('print')}</button>
                <button type="button" onClick={() => setConfirming(true)}>{t('renew')}</button>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}
