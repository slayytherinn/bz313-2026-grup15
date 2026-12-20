// Masa numarası alanı: masa ekleme ve numara değiştirme. Numara 1–999 (docs/CONTRACT.md Bölüm 1.3).

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

const TABLE_NO = /^[1-9]\d{0,2}$/;

interface Props {
  label: string;
  submitLabel: string;
  initial?: number;
  busy: boolean;
  onSubmit: (no: number) => void;
  onCancel?: () => void;
}

export function TableNumberForm({ label, submitLabel, initial, busy, onSubmit, onCancel }: Props) {
  const { t } = useTranslation('tables');
  const [text, setText] = useState(initial === undefined ? '' : String(initial));
  const [invalid, setInvalid] = useState(false);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const valid = TABLE_NO.test(text.trim());
    setInvalid(!valid);
    if (valid) onSubmit(Number(text.trim()));
  }

  return (
    <form className="table-number" onSubmit={handleSubmit} noValidate>
      <label>
        {label}
        <input inputMode="numeric" autoComplete="off" value={text} aria-invalid={invalid || undefined}
          onChange={(event) => setText(event.target.value)} />
      </label>
      {invalid && <p className="order-actions__error" role="alert">{t('error.number')}</p>}
      <div className="order-actions__row">
        <button type="submit" className="order-actions__approve" disabled={busy}>{submitLabel}</button>
        {onCancel && <button type="button" disabled={busy} onClick={onCancel}>{t('cancel')}</button>}
      </div>
    </form>
  );
}
