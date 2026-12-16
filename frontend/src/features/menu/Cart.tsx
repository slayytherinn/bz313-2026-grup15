import type { Dispatch, SetStateAction } from 'react';
import { useTranslation } from 'react-i18next';
import { formatMoney } from '../../shared/api/format';
import { pickLocalized } from '../../shared/i18n/localized';
import {
  addToCart,
  decreaseQuantity,
  removeFromCart,
  cartTotal,
  type CartItem,
} from './cartUtils';
import './Cart.css';

interface CartProps {
  cart: CartItem[];
  setCart: Dispatch<SetStateAction<CartItem[]>>;
  locked: boolean;
  setLocked: (value: boolean) => void;
}

export function Cart({ cart, setCart, locked }: CartProps) {
  const { t, i18n } = useTranslation('menu');

  return (
    <section className="cart-panel" aria-label={t('cart')}>
      <h2>{t('cart')}</h2>

      {cart.map((item) => {
        const name = pickLocalized(item.product.name, i18n.language);
        return (
          <div className="cart-item" key={item.product.id}>
            <div>
              <strong>{name}</strong>
              <p>{formatMoney(item.product.price * item.quantity)}</p>
            </div>
            <div className="cart-controls">
              <button
                type="button"
                disabled={locked}
                aria-label={t('decrease', { name })}
                onClick={() => setCart((prev) => decreaseQuantity(prev, item.product.id))}
              >
                −
              </button>
              <span>{item.quantity}</span>
              <button
                type="button"
                disabled={locked || item.quantity >= 20}
                aria-label={t('increase', { name })}
                onClick={() => setCart((prev) => addToCart(prev, item.product))}
              >
                +
              </button>
              <button
                type="button"
                disabled={locked}
                aria-label={t('remove', { name })}
                onClick={() => setCart((prev) => removeFromCart(prev, item.product.id))}
              >
                {t('removeButton')}
              </button>
            </div>
          </div>
        );
      })}

      {cart.length === 0 && <p>{t('cartEmpty')}</p>}

      <div className="cart-total">
        <strong>{t('estimatedTotal')}</strong>
        <strong>{formatMoney(cartTotal(cart))}</strong>
      </div>
    </section>
  );
}
