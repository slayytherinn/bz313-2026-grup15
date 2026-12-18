// Adisyondaki ödemeler; iptali ve düzeltmesi (H4, docs/CONTRACT.md Bölüm 4, madde 36–39).
// Kapanmış adisyonda da yapılır: iptal adisyonu yeniden açar, düzeltme durumunu değiştirmez.

import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { newIdempotencyKey } from '../../shared/api/client';
import { formatMoney, formatTime } from '../../shared/api/format';
import { StaffRole, type Bill, type Payment } from '../../shared/contract';
import { canTakePayment } from '../auth/access';
import { cancelPayment, correctPayment, type NewPayment, type PaymentChange } from './api';
import { PaymentChangeForm } from './PaymentChangeForm';
import { paymentChangeErrorKey } from './paymentChangeError';

interface Props {
  bill: Bill;
  role: StaffRole;
  onChanged: (bill: Bill) => void;
  /** Ekrandaki adisyon eskimiş olabilir. */
  onStale: () => void;
}

export function BillPayments({ bill, role, onChanged, onStale }: Props) {
  const { t } = useTranslation('kasa');
  const [open, setOpen] = useState<{ paymentId: number; form: 'cancel' | 'correct' } | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<ReturnType<typeof paymentChangeErrorKey> | null>(null);
  // Yanıtı alınamayan düzeltme aynı anahtarla yeniden gönderilir (Bölüm 4, madde 12).
  const attempt = useRef({ correction: '', key: '' });

  function toggle(next: typeof open) {
    setOpen(next);
    setMessage(null);
  }

  async function submit(payment: Payment, change: PaymentChange, newPayments: NewPayment[]) {
    setBusy(true);
    setMessage(null);
    try {
      const result = open?.form === 'cancel'
        ? await cancelPayment(payment.id, change)
        : await correctPayment(payment.id, { ...change, payments: newPayments }, keyFor(payment.id, newPayments));
      setOpen(null);
      onChanged(result.bill);
    } catch (error) {
      setMessage(paymentChangeErrorKey(error));
      onStale();
    } finally {
      setBusy(false);
    }
  }

  function keyFor(paymentId: number, newPayments: NewPayment[]): string {
    const correction = JSON.stringify([paymentId, newPayments]);
    if (attempt.current.correction !== correction) attempt.current = { correction, key: newIdempotencyKey() };
    return attempt.current.key;
  }

  return (
    <section className="bill-card" aria-label={t('bill.payments')}>
      <h2>{t('bill.payments')}</h2>
      {message && <p className="order-actions__error" role="alert">{t(message)}</p>}
      {bill.payments.length === 0 && <p className="pending__note">{t('bill.noPayments')}</p>}
      <ul className="bill-lines">
        {bill.payments.map((payment) => {
          const form = open?.paymentId === payment.id ? open.form : null;
          return (
            <li key={payment.id}>
              <PaymentLine payment={payment} />
              {canTakePayment(role) && payment.cancelledAt === null && (
                <div className="order-actions payment-change">
                  {form ? (
                    <PaymentChangeForm key={form} payment={payment} form={form} needsPin={role !== StaffRole.Manager}
                      busy={busy} onCancel={() => toggle(null)}
                      onSubmit={(change, newPayments) => submit(payment, change, newPayments)} />
                  ) : (
                    <div className="order-actions__row">
                      {(['correct', 'cancel'] as const).map((next) => (
                        <button key={next} type="button" disabled={busy}
                          onClick={() => toggle({ paymentId: payment.id, form: next })}>
                          {t(`paymentChange.${next}`)}
                        </button>
                      ))}
                    </div>
                  )}
                </div>
              )}
            </li>
          );
        })}
      </ul>
    </section>
  );
}

/** İptal edilen ödeme silinmez: üstü çizili ve nedeniyle listede kalır (madde 36). */
function PaymentLine({ payment }: { payment: Payment }) {
  const { t } = useTranslation('kasa');
  const cancelled = payment.cancelledAt !== null;
  return (
    <div className={cancelled ? 'order-line order-line--cancelled' : 'order-line'}>
      <span className="order-line__name">{t(`bill.method.${payment.method}`)}</span>
      <span className="bill-payment__info">
        {formatTime(payment.recordedAt)} · {payment.recordedBy.fullName}
        {payment.correctedFromPaymentId !== null && <small>{t('paymentChange.corrected')}</small>}
        {cancelled && <small>{t('bill.cancelled', { reason: payment.cancelReason })}</small>}
      </span>
      <span>{cancelled ? <s>{formatMoney(payment.amount)}</s> : formatMoney(payment.amount)}</span>
    </div>
  );
}
