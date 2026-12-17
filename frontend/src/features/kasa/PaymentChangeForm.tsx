// Ödeme iptali ve düzeltmesi formu (docs/CONTRACT.md Bölüm 4, madde 36–38). Kasiyer yönetici onay PIN'i girer.
// Yeni ödemelerin toplamını sunucu denetler; ön yüz hesaplamaz.

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { PaymentMethod, type Payment } from '../../shared/contract';
import { amountText, parseAmount } from './amount';
import type { NewPayment, PaymentChange } from './api';
import { ReasonForm } from './ReasonForm';

const PIN = /^\d{4}$/;

interface Props {
  payment: Payment;
  form: 'cancel' | 'correct';
  needsPin: boolean;
  busy: boolean;
  onSubmit: (change: PaymentChange, newPayments: NewPayment[]) => void;
  onCancel: () => void;
}

export function PaymentChangeForm({ payment, form, needsPin, busy, onSubmit, onCancel }: Props) {
  const { t } = useTranslation('kasa');
  const [pin, setPin] = useState('');
  // En sık düzeltme yöntem değişikliğidir: ilk satır aynı tutarla, öbür yöntemle gelir.
  const [lines, setLines] = useState([{
    method: payment.method === PaymentMethod.Cash ? PaymentMethod.Card : PaymentMethod.Cash as PaymentMethod,
    text: amountText(payment.amount),
  }]);
  const [invalid, setInvalid] = useState<'amount' | 'pin' | null>(null);

  function change(index: number, next: Partial<(typeof lines)[number]>) {
    setLines(lines.map((line, i) => (i === index ? { ...line, ...next } : line)));
  }

  function submit(reason: string) {
    const newPayments = lines.map(({ method, text }) => ({ method, amount: parseAmount(text) }));
    if (form === 'correct' && newPayments.some(({ amount }) => amount === null)) return setInvalid('amount');
    if (needsPin && !PIN.test(pin)) return setInvalid('pin');
    setInvalid(null);
    setPin(''); // PIN ekranda kalmaz; her denemede yeniden girilir.
    onSubmit({ reason, ...(needsPin && { approvalPin: pin }) }, form === 'correct' ? (newPayments as NewPayment[]) : []);
  }

  return (
    <ReasonForm
      label={t(`paymentChange.${form}Reason`)}
      submitLabel={t(`paymentChange.${form}Confirm`)}
      submitStyle={form === 'cancel' ? 'reject' : 'approve'}
      busy={busy}
      onSubmit={submit}
      onCancel={onCancel}
    >
      {form === 'correct' && (
        <fieldset className="order-editor" disabled={busy}>
          <legend>{t('paymentChange.newPayments')}</legend>
          {lines.map((line, index) => (
            <div key={index} className="payment-change__line">
              <select aria-label={t('paymentChange.method', { no: index + 1 })} value={line.method}
                onChange={(event) => change(index, { method: event.target.value as PaymentMethod })}>
                {Object.values(PaymentMethod).map((method) => (
                  <option key={method} value={method}>{t(`bill.method.${method}`)}</option>
                ))}
              </select>
              <input aria-label={t('paymentChange.amount', { no: index + 1 })} inputMode="decimal" autoComplete="off"
                value={line.text} onChange={(event) => change(index, { text: event.target.value })} />
              {lines.length > 1 && (
                <button type="button" aria-label={t('paymentChange.removeLine', { no: index + 1 })}
                  onClick={() => setLines(lines.filter((_, i) => i !== index))}>×</button>
              )}
            </div>
          ))}
          <button type="button" onClick={() => setLines([...lines, { method: PaymentMethod.Cash, text: '' }])}>
            {t('paymentChange.addLine')}
          </button>
        </fieldset>
      )}
      {needsPin && (
        <label className="payment-change__pin">
          {t('paymentChange.pin')}
          <input type="password" inputMode="numeric" autoComplete="off" maxLength={4} value={pin} disabled={busy}
            onChange={(event) => setPin(event.target.value)} />
        </label>
      )}
      {invalid && (
        <p className="order-actions__error" role="alert">
          {t(invalid === 'pin' ? 'paymentChange.pinFormat' : 'bill.pay.invalid')}
        </p>
      )}
    </ReasonForm>
  );
}
