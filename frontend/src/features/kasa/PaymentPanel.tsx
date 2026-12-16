// Tutar girerek ödeme kaydı (H4, #146). Kalan tutarı ve üst sınırı sunucu denetler (docs/CONTRACT.md Bölüm 4).

import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { newIdempotencyKey } from '../../shared/api/client';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { BillStatus, ErrorCodes, PaymentMethod, type Bill } from '../../shared/contract';
import { recordPayment } from './api';

type Message = 'invalid' | 'exceeds' | 'closed' | 'network' | 'failed' | 'alreadyRecorded';

interface Props {
  bill: Bill;
  onRecorded: (bill: Bill) => void;
  /** Ekrandaki adisyon eskimiş olabilir. */
  onStale: () => void;
}

export function PaymentPanel({ bill, onRecorded, onStale }: Props) {
  const { t } = useTranslation('kasa');
  const [method, setMethod] = useState<PaymentMethod>(PaymentMethod.Cash);
  const [text, setText] = useState('');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<Message | null>(null);
  // Yanıtı alınamayan ödeme aynı anahtarla yeniden gönderilir; sunucu iki kez kaydetmez (Bölüm 4, madde 12).
  const attempt = useRef({ payment: '', key: '' });

  async function submit(event: FormEvent) {
    event.preventDefault();
    const amount = parseAmount(text);
    if (amount === null) return setMessage('invalid');

    const payment = `${method} ${amount}`;
    if (attempt.current.payment !== payment) attempt.current = { payment, key: newIdempotencyKey() };
    setBusy(true);
    setMessage(null);
    try {
      const result = await recordPayment(bill.id, { method, amount }, attempt.current.key);
      // Yanıtı kaybolan ödeme bu arada listeye geldiyse sunucu yeni kayıt açmamış, eskisini dönmüştür.
      if (bill.payments.some((p) => p.id === result.payment.id)) setMessage('alreadyRecorded');
      attempt.current = { payment: '', key: '' };
      setText('');
      onRecorded(result.bill);
    } catch (error) {
      setMessage(messageFor(error));
      onStale();
    } finally {
      setBusy(false);
    }
  }

  const payable = bill.status === BillStatus.Open && bill.remaining > 0;
  if (!payable && !message) return null;

  return (
    <section className="bill-card" aria-label={t('bill.pay.title')}>
      <h2>{t('bill.pay.title')}</h2>
      {message && <p className="order-actions__error" role="alert">{t(`bill.pay.${message}`)}</p>}
      {payable && (
        <form className="pay-form" onSubmit={submit} noValidate>
          <fieldset disabled={busy}>
            <legend>{t('bill.pay.method')}</legend>
            {Object.values(PaymentMethod).map((value) => (
              <label key={value}>
                <input type="radio" name="method" checked={method === value} onChange={() => setMethod(value)} />
                {t(`bill.method.${value}`)}
              </label>
            ))}
          </fieldset>
          <label>
            {t('bill.pay.amount')}
            <input inputMode="decimal" autoComplete="off" value={text} disabled={busy}
              onChange={(event) => setText(event.target.value)} />
          </label>
          <button type="button" disabled={busy} onClick={() => setText(String(bill.remaining).replace('.', ','))}>
            {t('bill.pay.all')}
          </button>
          <button type="submit" className="pay-form__submit" disabled={busy}>{t('bill.pay.submit')}</button>
        </form>
      )}
    </section>
  );
}

/** "100", "100,5" ve "100.50" geçerlidir. "1.150" belirsiz olduğu için (1150 mi, 1,15 mi) kabul edilmez. */
function parseAmount(text: string): number | null {
  if (!/^\d+([.,]\d{1,2})?$/.test(text.trim())) return null;
  return Number(text.trim().replace(',', '.')) || null;
}

function messageFor(error: unknown): Message {
  if (error instanceof NetworkError) return 'network';
  if (isApiError(error, ErrorCodes.AmountExceedsRemaining)) return 'exceeds';
  if (isApiError(error, ErrorCodes.BillClosed)) return 'closed';
  return 'failed';
}
