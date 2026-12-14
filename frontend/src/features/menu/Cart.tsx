import { useRef, useState } from 'react';
import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import { newIdempotencyKey } from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { formatMoney, formatOrderNo } from '../../shared/api/format';
import { pickLocalized } from '../../shared/i18n/localized';
import {
  addToCart,
  decreaseQuantity,
  removeFromCart,
  cartTotal,
  type CartItem,
} from './cartUtils';
import { sendOrder, type OrderResponse } from './orderApi';
import './Cart.css';

interface CartProps {
  cart: CartItem[];
  setCart: Dispatch<SetStateAction<CartItem[]>>;
  locked: boolean;
  setLocked: (value: boolean) => void;
}

export function Cart({
  cart,
  setCart,
  locked,
  setLocked,
}: CartProps) {
  const { t, i18n } = useTranslation('menu');

  const [note, setNote] = useState('');
  const [error, setError] = useState('');
  const [sending, setSending] = useState(false);
  const [order, setOrder] = useState<OrderResponse | null>(null);

  const keyRef = useRef<string | null>(null);
  const sendingRef = useRef(false);

  async function submitOrder() {
    if (sendingRef.current) return;

    setError('');

    if (cart.length === 0) {
      setError('emptyCart');
      return;
    }

    const key = keyRef.current ?? newIdempotencyKey();
    keyRef.current = key;

    sendingRef.current = true;
    setSending(true);
    setLocked(true);

    try {
      const result = await sendOrder(
        {
          items: cart.map((item) => ({
            productId: item.product.id,
            quantity: item.quantity,
            removedIngredientIds: [],
          })),
          customerNote: note.trim(),
        },
        key
      );

      setOrder(result);
      setCart([]);
      setNote('');
      keyRef.current = null;
      setLocked(false);
    } catch (err: unknown) {
      if (isApiError(err)) {
        if (err.status === 400 || err.status === 409) {
          keyRef.current = null;
          setLocked(false);
        }

        switch (err.code) {
          case 'EMPTY_CART':
            setError('emptyCart');
            break;
          case 'PRODUCT_UNAVAILABLE':
            setError('productUnavailable');
            break;
          case 'INGREDIENT_NOT_REMOVABLE':
            setError('ingredientError');
            break;
          case 'BUSINESS_DAY_CLOSED':
            setError('businessClosed');
            break;
          default:
            setError(
              err.status === 401
                ? 'sessionExpired'
                : err.status === 400
                  ? 'validationError'
                  : 'orderError'
            );
        }
      } else {
        setError('retryOrder');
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
        const name = pickLocalized(
          item.product.name,
          i18n.language
        );

        return (
          <div className="cart-item" key={item.product.id}>
            <div>
              <strong>{name}</strong>
              <p className="num">
                {formatMoney(
                  item.product.price * item.quantity
                )}
              </p>
            </div>

            <div className="cart-controls">
              <button
                type="button"
                disabled={locked}
                aria-label={t('decrease', { name })}
                onClick={() =>
                  setCart((prev) =>
                    decreaseQuantity(prev, item.product.id)
                  )
                }
              >
                −
              </button>

              <span>{item.quantity}</span>

              <button
                type="button"
                disabled={locked || item.quantity >= 20}
                aria-label={t('increase', { name })}
                onClick={() =>
                  setCart((prev) =>
                    addToCart(prev, item.product)
                  )
                }
              >
                +
              </button>

              <button
                type="button"
                disabled={locked}
                aria-label={t('remove', { name })}
                onClick={() =>
                  setCart((prev) =>
                    removeFromCart(prev, item.product.id)
                  )
                }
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
        <div className="cart-success" role="status">
          <strong>{t('pendingApproval')}</strong>
          <p>{formatOrderNo(order.id)}</p>
          <p>{formatMoney(order.total)}</p>
        </div>
      )}
    </section>
  );
}