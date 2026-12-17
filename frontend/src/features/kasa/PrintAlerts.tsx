// "Fiş basılamadı" uyarıları ve yeniden basma (H6 AC2, docs/CONTRACT.md Bölüm 8.2).

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatOrderNo } from '../../shared/api/format';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes, PrintJobStatus, type PrintJobStatusChangedPayload } from '../../shared/contract';
import { canManageOrders } from '../auth/access';
import { useAuth } from '../auth/AuthProvider';
import { retryPrintJob } from './api';
import { removePrintAlert, setPrintAlertStatus, usePrintAlerts } from './printAlertStore';

export function PrintAlerts() {
  const { user } = useAuth();
  const jobs = usePrintAlerts();
  // Garson yeniden basamaz (Bölüm 5.3); uyarı, işlem yapabilene gösterilir.
  if (!user || !canManageOrders(user.role)) return null;
  return jobs.map((job) => <PrintAlert key={job.printJobId} job={job} />);
}

function PrintAlert({ job }: { job: PrintJobStatusChangedPayload }) {
  const { t } = useTranslation('kasa');
  const [error, setError] = useState<'print.network' | 'print.forbidden' | 'print.retryFailed' | null>(null);
  const waiting = job.status === PrintJobStatus.Pending;
  // Aktarma fişi bir siparişe bağlı değildir; masa numarasına güvenilmez.
  const name = job.orderId === null
    ? t('print.transfer')
    : `${t('table', { no: job.tableNo })} · ${formatOrderNo(job.orderId)}`;

  async function retry() {
    setError(null);
    // Yanıttan önce işaretlenir: yanıt gecikirken gelen yeni sonucun üzerine yazılmasın.
    setPrintAlertStatus(job.printJobId, PrintJobStatus.Pending);
    try {
      await retryPrintJob(job.printJobId);
    } catch (caught) {
      // Fiş artık "basılamadı" durumunda değil: başka kasadan gönderilmiş ya da basılmış.
      if (isApiError(caught, ErrorCodes.PrintJobNotFailed)) return removePrintAlert(job.printJobId);
      setPrintAlertStatus(job.printJobId, PrintJobStatus.Failed);
      if (caught instanceof NetworkError) setError('print.network');
      else setError(isApiError(caught, ErrorCodes.ForbiddenRole) ? 'print.forbidden' : 'print.retryFailed');
    }
  }

  return (
    <div className={`load-error${waiting ? ' load-error--notice' : ''}`} role="alert" aria-label={name}>
      <span>
        <strong>{name}</strong>
        <br />
        {t(waiting ? 'print.waiting' : 'print.failed')}
        {!waiting && job.lastError && ` (${job.lastError})`}
        {error && <><br />{t(error)}</>}
      </span>
      {waiting
        ? <button type="button" onClick={() => removePrintAlert(job.printJobId)}>{t('dismiss')}</button>
        : <button type="button" onClick={retry}>{t('print.retry')}</button>}
    </div>
  );
}
