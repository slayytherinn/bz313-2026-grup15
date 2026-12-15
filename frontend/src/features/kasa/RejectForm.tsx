// Ret nedeni alanı (H3 AC2, #142). Neden zorunlu, 3–200 karakter (docs/CONTRACT.md Bölüm 1.3).

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';

const MIN_LENGTH = 3;
const MAX_LENGTH = 200;

interface Props {
  busy: boolean;
  onSubmit: (reason: string) => void;
  onCancel: () => void;
}

export function RejectForm({ busy, onSubmit, onCancel }: Props) {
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
    <form className="reject-form" onSubmit={handleSubmit} noValidate>
      <label>
        {t('rejectReason')}
        <textarea
          autoFocus
          rows={2}
          maxLength={MAX_LENGTH}
          value={reason}
          aria-invalid={tooShort || undefined}
          onChange={(e) => setReason(e.target.value)}
        />
      </label>
      {tooShort && <p className="order-actions__error" role="alert">{t('reasonTooShort')}</p>}
      <div className="order-actions__row">
        <button type="submit" className="order-actions__reject" disabled={busy}>{t('rejectConfirm')}</button>
        <button type="button" disabled={busy} onClick={onCancel}>{t('rejectCancel')}</button>
      </div>
    </form>
  );
}
