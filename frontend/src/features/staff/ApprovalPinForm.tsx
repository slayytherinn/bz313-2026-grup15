// Yöneticinin onay PIN'i (docs/CONTRACT.md Bölüm 4, madde 38): kasiyer ödeme iptalinde ve düzeltmesinde bunu ister.

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { setApprovalPin } from './api';
import { staffErrorKey } from './staffError';

const PIN = /^\d{4}$/;

export function ApprovalPinForm() {
  const { t } = useTranslation('staff');
  const [pin, setPin] = useState('');
  const [repeat, setRepeat] = useState('');
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<'pin.format' | 'pin.mismatch' | ReturnType<typeof staffErrorKey> | null>(null);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setSaved(false);
    if (!PIN.test(pin)) return setError('pin.format');
    if (pin !== repeat) return setError('pin.mismatch');
    setError(null);
    setBusy(true);
    try {
      await setApprovalPin(pin);
      setSaved(true);
    } catch (caught) {
      setError(staffErrorKey(caught));
    } finally {
      setBusy(false);
      setPin(''); // PIN ekranda kalmaz.
      setRepeat('');
    }
  }

  return (
    <section className="bill-card order-actions" aria-label={t('pin.title')}>
      <h2>{t('pin.title')}</h2>
      <p className="pending__note">{t('pin.about')}</p>
      <form className="staff-form" onSubmit={handleSubmit} noValidate>
        <label>
          {t('pin.new')}
          <input type="password" inputMode="numeric" autoComplete="off" maxLength={4} value={pin} disabled={busy}
            onChange={(event) => setPin(event.target.value)} />
        </label>
        <label>
          {t('pin.repeat')}
          <input type="password" inputMode="numeric" autoComplete="off" maxLength={4} value={repeat} disabled={busy}
            onChange={(event) => setRepeat(event.target.value)} />
        </label>
        {error && <p className="order-actions__error" role="alert">{t(error)}</p>}
        {saved && <p role="status">{t('pin.saved')}</p>}
        <div className="order-actions__row">
          <button type="submit" className="order-actions__approve" disabled={busy}>{t('pin.save')}</button>
        </div>
      </form>
    </section>
  );
}
