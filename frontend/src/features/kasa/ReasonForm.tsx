// Neden alanı: ret (H3 AC2), düzeltme ve iptal (H10). Neden zorunlu, 3–200 karakter (docs/CONTRACT.md Bölüm 1.3).

import { useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';

const MIN_LENGTH = 3;
const MAX_LENGTH = 200;

interface Props {
  label: string;
  submitLabel: string;
  /** Ret ve iptal kırmızı, düzeltme yeşil düğmeyle gönderilir. */
  submitStyle?: 'approve' | 'reject';
  busy: boolean;
  /** Neden dışında bir eksik varsa gönderilemez. */
  disabled?: boolean;
  onSubmit: (reason: string) => void;
  onCancel: () => void;
  /** Neden alanının üstünde görünür. */
  children?: ReactNode;
}

export function ReasonForm({
  label, submitLabel, submitStyle = 'reject', busy, disabled = false, onSubmit, onCancel, children,
}: Props) {
  const { t } = useTranslation('kasa');
  const [reason, setReason] = useState('');
  const [tooShort, setTooShort] = useState(false);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const trimmed = reason.trim(); // Sunucu da baştaki ve sondaki boşlukları saymaz.
    setTooShort(trimmed.length < MIN_LENGTH);
    if (trimmed.length >= MIN_LENGTH) onSubmit(trimmed);
  }

  return (
    <form className="reason-form" onSubmit={handleSubmit} noValidate>
      {children}
      <label>
        {label}
        <textarea
          autoFocus={!children}
          rows={2}
          maxLength={MAX_LENGTH}
          value={reason}
          aria-invalid={tooShort || undefined}
          onChange={(e) => setReason(e.target.value)}
        />
      </label>
      {tooShort && <p className="order-actions__error" role="alert">{t('reasonTooShort')}</p>}
      <div className="order-actions__row">
        <button type="submit" className={`order-actions__${submitStyle}`} disabled={busy || disabled}>
          {submitLabel}
        </button>
        <button type="button" disabled={busy} onClick={onCancel}>{t('rejectCancel')}</button>
      </div>
    </form>
  );
}
