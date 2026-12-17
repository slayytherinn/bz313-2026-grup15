// Adisyondaki siparişlerin değişiklik geçmişine bağlantılar; yalnızca yönetici görür (H10 AC3).

import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { formatOrderNo } from '../../shared/api/format';
import type { Bill } from '../../shared/contract';
import './translations';

export function OrderHistoryLinks({ bill }: { bill: Bill }) {
  const { t } = useTranslation('orderHistory');
  const orderIds = [...new Set(bill.items.map((item) => item.orderId))];
  if (orderIds.length === 0) return null;

  return (
    <section className="bill-card" aria-label={t('title')}>
      <h2>{t('title')}</h2>
      <ul className="bill-lines">
        {orderIds.map((id) => (
          <li key={id} className="order-line">
            <Link className="bill-back" to={`/yonetim/siparis/${id}/gecmis`} state={{ billPath: `/kasa/adisyon/${bill.id}` }}>
              {formatOrderNo(id)}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
