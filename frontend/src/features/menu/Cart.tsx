import { useRef, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import { newIdempotencyKey } from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { formatMoney, formatOrderNo } from '../../shared/api/format';
import { pickLocalized } from '../../shared/i18n/localized';
import {
  addToCart,
  cartKey,
  removableIngredients,
  validRemoval,
  decreaseQuantity,
  removeFromCart,
  cartTotal,
  type CartItem,
} from './cartUtils';
import { ErrorCodes, OrderStatus, type Order } from '../../shared/contract';
import { sendOrder, type OrderRequest } from './orderApi';
import './Cart.css';

const messages: Record<string, string> = {
  [ErrorCodes.EmptyCart]: 'emptyCart',
  [ErrorCodes.ValidationFailed]: 'validationError',
  [ErrorCodes.ProductUnavailable]: 'productUnavailable',
  [ErrorCodes.IngredientNotRemovable]: 'ingredientError',
  [ErrorCodes.BusinessDayClosed]: 'businessClosed',
};

interface CartProps {
  order?: Order;
  onOrderChange?: (order?: Order) => void;
  initialNote: string;
  onSessionExpired: (request: OrderRequest) => void;
  cart: CartItem[];
  setCart: Dispatch<SetStateAction<CartItem[]>>;
  locked: boolean;
  setLocked: (value: boolean) => void;
}

export function Cart({
  order,
  onOrderChange,
  cart,
  setCart,
  locked,
  setLocked,
  initialNote,
  onSessionExpired,
}: CartProps) {
  const { t, i18n } = useTranslation('menu');

  const [note, setNote] = useState(initialNote);
  const [error, setError] = useState('');
  const [sending, setSending] = useState(false);

  const keyRef = useRef<string | null>(null);
  const sendingRef = useRef(false);

  async function submitOrder() {
    if (sendingRef.current) return;

    setError('');

    if (cart.length === 0) {
      setError('emptyCart');
      return;
    }

    if (!keyRef.current && cart.some(item => !item.product.isAvailable)) {
      setError('productUnavailable');
      return;
    }

    if (!keyRef.current && cart.some(item => !validRemoval(item.product, item.removedIngredientIds))) {
      setError('ingredientError');
      return;
    }

    onOrderChange?.();
    const key = keyRef.current ?? newIdempotencyKey();
    keyRef.current = key;

    sendingRef.current = true;
    setSending(true);
    setLocked(true);

    const request: OrderRequest = {
      items: cart.map(({ product, quantity, removedIngredientIds = [] }) => ({
        productId: product.id,
        quantity,
        removedIngredientIds,
      })),
      customerNote: note.trim(),
    };

    try {
      const result = await sendOrder(request, key);
      onOrderChange?.(result);
      setCart([]);
      setNote('');
      keyRef.current = null;
      setLocked(false);
    } catch (err: unknown) {
      if (isApiError(err) && err.status === 401) {
        onSessionExpired(request);
      } else if (isApiError(err) && (err.status === 400 || err.status === 409)) {
        keyRef.current = null;
        setLocked(false);
        const fallback = err.status === 400 ? 'validationError' : 'orderError';
        setError(messages[err.code ?? ''] ?? fallback);
      } else {
        // Sonucu belirsiz isteğin içeriği ve anahtarı tekrar için sabit kalır.
        setError(isApiError(err) ? 'orderError' : 'retryOrder');
      }
    } finally {
      sendingRef.current = false;
      setSending(false);
    }
  }

  return (
    <section className="cart-panel" aria-label={t('cart')}>
      <h2>{t('cart')}</h2>

      {cart.map((item) => {
        const { product, removedIngredientIds: ids } = item;
        const title = pickLocalized(product.name, i18n.language);
        const removed = removableIngredients(product).filter(i => ids?.includes(i.id))
          .map(i => pickLocalized(i.name, i18n.language));
        const invalid = !validRemoval(product, ids);
        const detail = invalid ? t('ingredientError') : removed.length
          ? t('omitted', { names: removed.join(', ') }) : '';
        const name = detail ? title + ' · ' + detail : title;
        return (
          <div className="cart-item" key={cartKey(item)}>
            <div>
              <strong>{title}</strong>
              {detail && <p>{detail}</p>}
              {!item.product.isAvailable && <p>{t('productUnavailable')}</p>}
              <p>{formatMoney(item.product.price * item.quantity)}</p>
            </div>
            <div className="cart-controls">
              <button
                type="button"
                disabled={locked}
                aria-label={t('decrease', { name })}
                onClick={() => setCart(prev => decreaseQuantity(prev, product.id, ids))}
              >
                −
              </button>
              <span>{item.quantity}</span>
              <button
                type="button"
                disabled={locked || invalid || !product.isAvailable || item.quantity >= 20}
                aria-label={t('increase', { name })}
                onClick={() => setCart(prev => addToCart(prev, product, ids))}
              >
                +
              </button>
              <button
                type="button"
                disabled={locked}
                aria-label={t('remove', { name })}
                onClick={() => setCart(prev => removeFromCart(prev, product.id, ids))}
              >
                {t('removeButton')}
              </button>
            </div>
          </div>
        );
      })}

      {cart.length === 0 && <p>{t('cartEmpty')}</p>}

      <label htmlFor="customer-note">
        {t('customerNote')}
      </label>

      <textarea
        id="customer-note"
        value={note}
        maxLength={200}
        disabled={locked}
        onChange={(event) => setNote(event.target.value)}
      />

      <div className="cart-total">
        <strong>{t('estimatedTotal')}</strong>
        <strong className="num">
          {formatMoney(cartTotal(cart))}
        </strong>
      </div>

      <button
        type="button"
        className="cart-submit"
        disabled={sending}
        onClick={submitOrder}
      >
        {sending ? t('sending') : t('sendOrder')}
      </button>

      {error && <p role="alert">{t(error)}</p>}

      {order && (
        <div className="cart-success" role={order.status === OrderStatus.Rejected ? 'alert' : 'status'}>
          <strong>{t(order.status === OrderStatus.PendingApproval ? 'pendingApproval' : order.status)}</strong>
          <p>{formatOrderNo(order.id)}</p>
          <p>{formatMoney(order.total)}</p>
        </div>
      )}
    </section>
  );
}
