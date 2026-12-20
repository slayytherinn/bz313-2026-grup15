// Masa aktarma (H17, docs/CONTRACT.md Bölüm 4, madde 20–27): açık adisyonun ürünleri başka masaya taşınır.

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { BillStatus, type Bill } from '../../shared/contract';
import { transferItems, type TransferRequest } from './api';
import { TransferForm } from './TransferForm';
import { transferErrorKey } from './transferError';

interface Props {
  bill: Bill;
  onTransferred: (bill: Bill) => void;
  /** Ekrandaki adisyon eskimiş olabilir. */
  onStale: () => void;
}

export function TransferPanel({ bill, onTransferred, onStale }: Props) {
  const { t } = useTranslation('kasa');
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<ReturnType<typeof transferErrorKey> | null>(null);
  const [target, setTarget] = useState<Bill | null>(null);

  async function submit(request: TransferRequest) {
    setBusy(true);
    setError(null);
    try {
      const { sourceBill, targetBill } = await transferItems(bill.id, request);
      setOpen(false);
      setTarget(targetBill);
      onTransferred(sourceBill);
    } catch (caught) {
      setError(transferErrorKey(caught));
      onStale();
    } finally {
      setBusy(false);
    }
  }

  function toggle(next: boolean) {
    setOpen(next);
    setError(null);
    setTarget(null);
  }

  const blocker = blockerOf(bill);
  const transferable = bill.status === BillStatus.Open && bill.items.length > 0;
  if (!transferable && !target && !error) return null;

  return (
    <section className="bill-card order-actions transfer" aria-label={t('transfer.title')}>
      <h2>{t('transfer.title')}</h2>
      {error && error !== blocker && <p className="order-actions__error" role="alert">{t(error)}</p>}
      {target && (
        <p role="status">
          {t('transfer.done', { no: target.tableNo })}{' '}
          <Link to={`/kasa/adisyon/${target.id}`}>{t('transfer.openTarget', { no: target.tableNo })}</Link>
        </p>
      )}
      {transferable && blocker && <p className="pending__note">{t(blocker)}</p>}
      {transferable && !blocker && open && (
        <TransferForm bill={bill} busy={busy} onSubmit={submit} onCancel={() => toggle(false)} />
      )}
      {transferable && !blocker && !open && (
        <div className="order-actions__row">
          <button type="button" onClick={() => toggle(true)}>{t('transfer.start')}</button>
        </div>
      )}
    </section>
  );
}

/** Aktarmaya engel durum: onay bekleyen sipariş (madde 20) ya da alınmış ödeme (madde 21). */
function blockerOf(bill: Bill) {
  if (bill.pendingOrders.length > 0) return 'transfer.hasPendingOrders';
  if (bill.payments.some((payment) => payment.cancelledAt === null)) return 'transfer.hasPayments';
  return null;
}
