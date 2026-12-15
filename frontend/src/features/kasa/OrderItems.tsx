// Sipariş kartındaki ürün satırları ve müşteri notu (H5, #127).
// Ürün ve malzeme adları seçili dilde; çevirisi yoksa Türkçesi gösterilir (H12).

import { useTranslation } from 'react-i18next';
import { formatMoney } from '../../shared/api/format';
import type { Order, OrderItem } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';

export function OrderItems({ order }: { order: Order }) {
  const { t } = useTranslation('kasa');
  return (
    <>
      <ul className="order-items">
        {order.items.map((item) => (
          <OrderLine key={item.id} item={item} />
        ))}
      </ul>
      {order.customerNote && (
        <p className="order-note">
          <strong>{t('customerNote')}</strong> “{order.customerNote}”
        </p>
      )}
    </>
  );
}

function OrderLine({ item }: { item: OrderItem }) {
  const { t, i18n } = useTranslation('kasa');
  return (
    <li className={item.isCancelled ? 'order-line order-line--cancelled' : 'order-line'}>
      <span className="order-line__qty">{item.quantity}</span>
      <span className="order-line__name">
        {pickLocalized(item.productName, i18n.language)}
        {item.removedIngredients.map((removed) => (
          <small key={removed.id}>− {pickLocalized(removed.name, i18n.language)}</small>
        ))}
      </span>
      <span className="order-line__amount">
        {item.isCancelled ? t('cancelledLine') : formatMoney(item.lineTotal)}
      </span>
    </li>
  );
}
