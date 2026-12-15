// Sipariş kartının düğmeleri (H3, #142). Düzeltme (H10) düğmesi de buraya gelir.

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes, type Order } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { approveOrder, rejectOrder } from './api';
import { RejectForm } from './RejectForm';

interface Props {
  order: Order;
  onDecided: () => void;
  /** Sipariş bu ekranın haberi olmadan sonuçlanmış (409 ORDER_NOT_PENDING). */
  onAlreadyDecided: () => void;
}

export function OrderActions({ order, onDecided, onAlreadyDecided }: Props) {
  const { t, i18n } = useTranslation('kasa');
  const [rejecting, setRejecting] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  async function decide(send: () => Promise<Order>) {
    setBusy(true);
    setError(null);
    try {
      await send();
      onDecided();
    } catch (caught) {
      if (isApiError(caught, ErrorCodes.OrderNotPending)) onAlreadyDecided();
      else setError(caught);
      setBusy(false);
    }
  }

  function errorText(): string {
    if (isApiError(error, ErrorCodes.ProductUnavailable)) {
      const names = unavailableProducts(error.problem.details, order, i18n.language);
      return t('approveError.unavailable', { names: names.join(', ') });
    }
    if (error instanceof NetworkError) return t('approveError.network');
    return t(rejecting ? 'rejectError' : 'approveError.unknown');
  }

  function toggleForm(open: boolean) {
    setRejecting(open);
    setError(null);
  }

  return (
    <div className="order-actions">
      {error !== null && <p className="order-actions__error" role="alert">{errorText()}</p>}
      {rejecting ? (
        <RejectForm
          busy={busy}
          onSubmit={(reason) => decide(() => rejectOrder(order.id, reason))}
          onCancel={() => toggleForm(false)}
        />
      ) : (
        <div className="order-actions__row">
          <button
            type="button"
            className="order-actions__approve"
            disabled={busy}
            onClick={() => decide(() => approveOrder(order.id))}
          >
            {t('approve')}
          </button>
          <button type="button" className="order-actions__reject" disabled={busy} onClick={() => toggleForm(true)}>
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
