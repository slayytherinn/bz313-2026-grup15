// "Günü kapat" (docs/CONTRACT.md Bölüm 4, madde 44–45). Geri alınamadığı için önce onay istenir.

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';
import { closeDay } from './api';

const KEYS = {
  [ErrorCodes.DayAlreadyClosed]: 'close.already',
  [ErrorCodes.DayHasOpenBills]: 'close.openBills',
  [ErrorCodes.ForbiddenRole]: 'close.forbidden',
  [ErrorCodes.ValidationFailed]: 'invalidDay',
} as const;

function errorKey(error: unknown) {
  if (error instanceof NetworkError) return 'close.network';
  const code = error instanceof ApiError ? error.code : undefined;
  return (code && KEYS[code as keyof typeof KEYS]) || 'close.failed';
}

interface Props {
  day: string;
  isToday: boolean;
  /** Yanıtı kaybolan kapatma gerçekleşmiş olabilir: sonuç ne olursa olsun rapor yenilenir. */
  onSettled: () => void;
}

export function CloseDay({ day, isToday, onSettled }: Props) {
  const { t } = useTranslation('reports');
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<ReturnType<typeof errorKey> | null>(null);

  async function close() {
    setBusy(true);
    setError(null);
    try {
      await closeDay(day);
    } catch (caught) {
      setError(errorKey(caught));
    } finally {
      setBusy(false);
      setConfirming(false);
      onSettled();
    }
  }

  return (
    <section className="bill-card order-actions" aria-label={t('close.title')}>
      <h2>{t('close.title')}</h2>
      {error && <p className="order-actions__error" role="alert">{t(error)}</p>}
      {confirming ? (
        <>
          <p>{t(isToday ? 'close.warningToday' : 'close.warning')}</p>
          <div className="order-actions__row">
            <button type="button" className="order-actions__reject" disabled={busy} onClick={close}>
              {t('close.confirm')}
            </button>
            <button type="button" disabled={busy} onClick={() => setConfirming(false)}>{t('close.cancel')}</button>
          </div>
        </>
      ) : (
        <div className="order-actions__row">
          <button type="button" onClick={() => setConfirming(true)}>{t('close.title')}</button>
        </div>
      )}
    </section>
  );
}
