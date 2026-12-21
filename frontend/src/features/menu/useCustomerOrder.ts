import { useRef, useState } from 'react';
import { apiRequest } from '../../shared/api/client';
import { OrderStatus, type Order, type OrderStatusChangedPayload } from '../../shared/contract';

function applyStatus(order: Order, event: OrderStatusChangedPayload): Order {
  if (order.id !== event.orderId || order.tableNo !== event.tableNo) return order;
  if (order.status === OrderStatus.Rejected || order.status === OrderStatus.Cancelled) return order;
  return { ...order, status: event.status, printStatus: event.printStatus };
}

export function useCustomerOrder(locked: boolean) {
  const [order, setOrder] = useState<Order>();
  // Karar, POST yanıtından önce veya aynı anahtarla tekrar deneme sırasında gelebilir.
  const early = useRef(new Map<number, OrderStatusChangedPayload>());

  function changed(event: OrderStatusChangedPayload) {
    if (locked) early.current.set(event.orderId, event);
    setOrder(current => current && applyStatus(current, event));
  }

  function onOrderChange(result?: Order) {
    if (!result) return setOrder(undefined);
    const event = early.current.get(result.id);
    early.current.clear();
    setOrder(event ? applyStatus(result, event) : result);
  }

  async function reconnect() {
    if (!order || order.status !== OrderStatus.PendingApproval) return;
    try {
      const orders = await apiRequest<Order[]>('/public/orders');
      const latest = orders.find(o => o.id === order.id && o.tableNo === order.tableNo);
      // Son ret adisyonu kapatabilir. Boş liste veya geç gelen yanıt canlı kararı silmemeli.
      if (latest && latest.status !== OrderStatus.PendingApproval) {
        setOrder(current => current === order ? latest : current);
      }
    } catch {
      // Geçici bağlantı hatasında son bilinen durum ekranda kalır.
    }
  }

  return { order, onOrderChange, changed, reconnect };
}
