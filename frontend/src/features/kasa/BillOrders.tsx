// Adisyondaki onaylı siparişlerin düzeltilmesi ve iptali (H10, docs/CONTRACT.md Bölüm 4, madde 10, 34, 35).

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatOrderNo } from '../../shared/api/format';
import { BillStatus, OrderStatus, type Bill, type BillItem, type Order } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { cancelOrder, editOrder } from './api';
import { changeErrorKey } from './changeError';
import { OrderEditor } from './OrderEditor';
import { ReasonForm } from './ReasonForm';

interface Props {
  bill: Bill;
  /** Sipariş değişti ya da ekrandaki adisyon eskimiş olabilir. */
  onChanged: () => void;
}

export function BillOrders({ bill, onChanged }: Props) {
  const { t, i18n } = useTranslation('kasa');
  const [open, setOpen] = useState<{ orderId: number; form: 'edit' | 'cancel' } | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<ReturnType<typeof changeErrorKey> | 'change.transferredKept' | null>(null);

  function toggle(next: typeof open) {
    setOpen(next);
    setMessage(null);
  }

  async function send(request: () => Promise<Order>) {
    setBusy(true);
    setMessage(null);
    try {
      const order = await request();
      setOpen(null);
      // İptal edilen siparişin başka masaya aktarılmış satırları iptal edilmez; sipariş onaylı kalır (madde 35).
      if (open?.form === 'cancel' && order.status === OrderStatus.Approved) setMessage('change.transferredKept');
    } catch (error) {
      setMessage(changeErrorKey(error));
    } finally {
      setBusy(false);
      onChanged();
    }
  }

  const describe = (item: BillItem) => `${item.quantity} × ${pickLocalized(item.productName, i18n.language)}`;
  const orders = bill.status === BillStatus.Open ? groupByOrder(bill.items) : [];
  if (orders.length === 0 && !message) return null;

  return (
    <section className="bill-card" aria-label={t('change.title')}>
      <h2>{t('change.title')}</h2>
      {message && <p className="order-actions__error" role="alert">{t(message)}</p>}
      {orders.map(([orderId, items]) => {
        // Aktarılmış satırın siparişi başka masanındır: iptal o masadaki satırları siler, buradan yapılmaz.
        const own = items.some((item) => item.transferredFromTableNo === null);
        const form = open?.orderId === orderId ? open.form : null;
        return (
          <div key={orderId} className="order-actions" role="group" aria-label={formatOrderNo(orderId)}>
            <h3>{formatOrderNo(orderId)}</h3>
            {form === 'edit' && (
              <OrderEditor
                lines={items.map((item) => ({
                  id: item.orderItemId, name: pickLocalized(item.productName, i18n.language), quantity: item.quantity,
                }))}
                busy={busy}
                emptyHint={own ? t('change.emptyApproved') : undefined}
                onSubmit={(lines, reason) => send(() => editOrder(orderId, lines, reason))}
                onCancel={() => toggle(null)}
              />
            )}
            {form === 'cancel' && (
              <ReasonForm
                label={t('change.cancelReason')}
                submitLabel={t('change.cancelConfirm')}
                busy={busy}
                onSubmit={(reason) => send(() => cancelOrder(orderId, reason))}
                onCancel={() => toggle(null)}
              />
            )}
            {!form && (
              <>
                <p className="pending__note">{items.map(describe).join(', ')}</p>
                <div className="order-actions__row">
                  <button type="button" disabled={busy} onClick={() => toggle({ orderId, form: 'edit' })}>
                    {t('change.edit')}
                  </button>
                  {own && (
                    <button type="button" disabled={busy} onClick={() => toggle({ orderId, form: 'cancel' })}>
                      {t('change.cancel')}
                    </button>
                  )}
                </div>
              </>
            )}
          </div>
        );
      })}
    </section>
  );
}

/** Satırları sipariş numarasına göre toplar; adisyondaki sırayı korur. */
function groupByOrder(items: BillItem[]): [number, BillItem[]][] {
  const orders = new Map<number, BillItem[]>();
  for (const item of items) orders.set(item.orderId, [...(orders.get(item.orderId) ?? []), item]);
  return [...orders];
}
