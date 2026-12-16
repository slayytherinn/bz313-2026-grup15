// Ödeme kaydı (H4, #146): tutar girerek ya da ürün seçerek. Kalan tutarı, ürünlerin tutarını ve
// üst sınırı sunucu belirler (docs/CONTRACT.md Bölüm 4, madde 40–42).

import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { newIdempotencyKey } from '../../shared/api/client';
import { formatMoney } from '../../shared/api/format';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { BillStatus, ErrorCodes, PaymentMethod, type Bill } from '../../shared/contract';
import { recordPayment, type PaymentRequest } from './api';
import { ItemPicker, unpaidQuantity, type Selection } from './ItemPicker';
import { useQuote } from './useQuote';

type Message =
  | 'invalid' | 'exceeds' | 'closed' | 'notPayable' | 'forbidden' | 'network' | 'failed' | 'alreadyRecorded';
type Mode = 'byAmount' | 'byItems';

interface Props {
  bill: Bill;
  onRecorded: (bill: Bill) => void;
  /** Ekrandaki adisyon eskimiş olabilir. */
  onStale: () => void;
}

export function PaymentPanel({ bill, onRecorded, onStale }: Props) {
  const { t } = useTranslation('kasa');
  const [mode, setMode] = useState<Mode>('byAmount');
  const [method, setMethod] = useState<PaymentMethod>(PaymentMethod.Cash);
  const [text, setText] = useState('');
  const [selection, setSelection] = useState<Selection>({});
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<Message | null>(null);
  // Yanıtı alınamayan ödeme aynı anahtarla yeniden gönderilir; sunucu iki kez kaydetmez (Bölüm 4, madde 12).
  const attempt = useRef({ payment: '', key: '' });

  const unpaid = bill.items.filter((item) => unpaidQuantity(item) > 0);
  // Adisyon bu arada yenilenip ödenmemiş adet azaldıysa seçim de azalır.
  const items = unpaid
    .map((item) => ({
      orderItemId: item.orderItemId,
      quantity: Math.min(selection[item.orderItemId] ?? 0, unpaidQuantity(item)),
    }))
    .filter((item) => item.quantity > 0);
  const quote = useQuote(bill.id, mode === 'byItems' ? items : [], onStale);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const amount = parseAmount(text);
    if (mode === 'byAmount' && amount === null) return setMessage('invalid');

    const request: PaymentRequest = mode === 'byItems' ? { method, items } : { method, amount: amount! };
    const payment = JSON.stringify(request);
    if (attempt.current.payment !== payment) attempt.current = { payment, key: newIdempotencyKey() };
    setBusy(true);
    setMessage(null);
    try {
      const result = await recordPayment(bill.id, request, attempt.current.key);
      // Yanıtı kaybolan ödeme bu arada listeye geldiyse sunucu yeni kayıt açmamış, eskisini dönmüştür.
      if (bill.payments.some((p) => p.id === result.payment.id)) setMessage('alreadyRecorded');
      attempt.current = { payment: '', key: '' };
      setText('');
      setSelection({});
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
            <legend>{t('bill.pay.mode')}</legend>
            {(['byAmount', 'byItems'] as const).map((value) => (
              <label key={value}>
                <input type="radio" name="mode" checked={mode === value} onChange={() => setMode(value)} />
                {t(`bill.pay.${value}`)}
              </label>
            ))}
          </fieldset>
          <fieldset disabled={busy}>
            <legend>{t('bill.pay.method')}</legend>
            {Object.values(PaymentMethod).map((value) => (
              <label key={value}>
                <input type="radio" name="method" checked={method === value} onChange={() => setMethod(value)} />
                {t(`bill.method.${value}`)}
              </label>
            ))}
          </fieldset>
          {mode === 'byAmount' ? (
            <>
              <label>
                {t('bill.pay.amount')}
                <input inputMode="decimal" autoComplete="off" value={text} disabled={busy}
                  onChange={(event) => setText(event.target.value)} />
              </label>
              <button type="button" disabled={busy} onClick={() => setText(String(bill.remaining).replace('.', ','))}>
                {t('bill.pay.all')}
              </button>
            </>
          ) : (
            <fieldset className="pay-form__items" disabled={busy}>
              <legend>{t('bill.pay.items')}</legend>
              {unpaid.length === 0 && <p className="pending__note">{t('bill.pay.noUnpaidItems')}</p>}
              <ItemPicker items={unpaid} selection={Object.fromEntries(items.map((i) => [i.orderItemId, i.quantity]))}
                onChange={setSelection} />
              {quote.error && (
                <div className="load-error" role="alert">
                  <span>{t(`bill.pay.${quote.error}`)}</span>
                  <button type="button" onClick={quote.retry}>{t('retry')}</button>
                </div>
              )}
              {quote.amount !== null && <p>{t('bill.pay.quote')} <strong>{formatMoney(quote.amount)}</strong></p>}
            </fieldset>
          )}
          <button type="submit" className="pay-form__submit"
            disabled={busy || (mode === 'byItems' && quote.amount === null)}>
            {t('bill.pay.submit')}
          </button>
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
  if (isApiError(error, ErrorCodes.OrderItemNotPayable)) return 'notPayable';
  if (isApiError(error, ErrorCodes.ForbiddenRole)) return 'forbidden';
  return 'failed';
}
