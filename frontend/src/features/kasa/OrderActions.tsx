// Sipariş kartının düğmeleri: onay ve ret (H3, #142), düzeltme (H10).

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes, type Order } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { approveOrder, editOrder, rejectOrder } from './api';
import { changeErrorKey } from './changeError';
import { OrderEditor } from './OrderEditor';
import { ReasonForm } from './ReasonForm';

interface Props {
  order: Order;
  onDecided: () => void;
  onEdited: () => void;
  /** Sipariş bu ekranın haberi olmadan sonuçlanmış (409 ORDER_NOT_PENDING / ORDER_NOT_EDITABLE). */
  onAlreadyDecided: () => void;
}

export function OrderActions({ order, onDecided, onEdited, onAlreadyDecided }: Props) {
  const { t, i18n } = useTranslation('kasa');
  const [form, setForm] = useState<'reject' | 'edit' | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function send(request: () => Promise<Order>, onDone: () => void) {
    setBusy(true);
    setError(null);
    try {
      await request();
      onDone();
    } catch (caught) {
      const decided =
        isApiError(caught, ErrorCodes.OrderNotPending) || isApiError(caught, ErrorCodes.OrderNotEditable);
      if (decided) onAlreadyDecided();
      else setError(caught);
      setBusy(false);
    }
  }

  function handleEdited() {
    setForm(null);
    setBusy(false);
    onEdited();
  }

  function errorText(): string {
    if (form === 'edit') return t(changeErrorKey(error));
    if (isApiError(error, ErrorCodes.ProductUnavailable)) {
      const names = unavailableProducts(error.problem.details, order, i18n.language);
      return t('approveError.unavailable', { names: names.join(', ') });
    }
    if (error instanceof NetworkError) return t('approveError.network');
    return t(form === 'reject' ? 'rejectError' : 'approveError.unknown');
  }

  function toggleForm(next: typeof form) {
    setForm(next);
    setError(null);
  }

  return (
    <div className="order-actions">
      {error !== null && <p className="order-actions__error" role="alert">{errorText()}</p>}
      {form === 'reject' && (
        <ReasonForm
          label={t('rejectReason')}
          submitLabel={t('rejectConfirm')}
          busy={busy}
          onSubmit={(reason) => send(() => rejectOrder(order.id, reason), onDecided)}
          onCancel={() => toggleForm(null)}
        />
      )}
      {form === 'edit' && (
        <OrderEditor
          lines={order.items.filter((item) => !item.isCancelled).map((item) => ({
            id: item.id, name: pickLocalized(item.productName, i18n.language), quantity: item.quantity,
          }))}
          busy={busy}
          emptyHint={t('change.emptyPending')}
          onSubmit={(lines, reason) => send(() => editOrder(order.id, lines, reason), handleEdited)}
          onCancel={() => toggleForm(null)}
        />
      )}
      {!form && (
        <div className="order-actions__row">
          <button
            type="button"
            className="order-actions__approve"
            disabled={busy}
            onClick={() => send(() => approveOrder(order.id), onDecided)}
          >
            {t('approve')}
          </button>
          <button type="button" disabled={busy} onClick={() => toggleForm('edit')}>{t('change.edit')}</button>
          <button type="button" className="order-actions__reject" disabled={busy} onClick={() => toggleForm('reject')}>
            {t('reject')}
          </button>
        </div>
      )}
    </div>
  );
}

/** Sunucu yalnız Türkçe ad gönderir (CONTRACT Bölüm 1.1); seçili dildeki ad siparişten alınır. */
function unavailableProducts(details: unknown, order: Order, language: string): string[] {
  const products = (details ?? []) as { productId: number; productName: string }[];
  return products.map(({ productId, productName }) => {
    const item = order.items.find((i) => i.productId === productId);
    return item ? pickLocalized(item.productName, language) : productName;
  });
}
