// Onay bekleyen siparişler: liste REST ile yüklenir, yeni siparişler canlı gelir (H5 AC1).
// Bağlantı koparsa yeniden bağlanılır ve kaçırılan siparişler için liste yeniden yüklenir (H5 AC2).
// Başka bir kasada sonuçlanan sipariş listeden kendiliğinden düşer (H3, #142).

import { useCallback, useEffect, useRef, useState } from 'react';
import { HubEvents, OrderStatus, type Order, type OrderStatusChangedPayload, type WaiterCalledPayload } from '../../shared/contract';
import { byArrival, getPendingOrders } from './api';
import { connectLive } from './live';

export interface PendingOrders {
  /** Henüz yüklenmediyse null. */
  orders: Order[] | null;
  /** Canlı bağlantı açık mı; ilk bağlantının sonucu belli olana kadar null. */
  online: boolean | null;
  /** Son yükleme başarısız oldu; önceki liste varsa eski olabilir. */
  failed: boolean;
  reload: () => void;
  /** Sonuçlanan siparişi listeden çıkarır; önceden başlamış bir yükleme onu geri getirmez. */
  settle: (id: number) => void;
}

/**
 * onTablesChanged: masaların durumu değişmiş olabilir. onWaiterCalled: bir masa garson çağırdı.
 * İkisi de değişmeyen işlevler olmalıdır, yoksa bağlantı yeniden kurulur.
 */
export function usePendingOrders(
  onTablesChanged: () => void, onWaiterCalled: (call: WaiterCalledPayload) => void,
): PendingOrders {
  const [orders, setOrders] = useState<Order[] | null>(null);
  const [online, setOnline] = useState<boolean | null>(null);
  const [failed, setFailed] = useState(false);
  const [settled, setSettled] = useState<readonly number[]>([]);
  const loadRef = useRef(() => {});
  const settle = useCallback((id: number) => setSettled((ids) => [...ids, id]), []);

  useEffect(() => {
    let request = new AbortController();
    // Son yükleme başladıktan sonra canlı gelenler; yanıtta henüz olmayabilirler.
    let arrived: Order[] = [];

    function load() {
      request.abort();
      request = new AbortController();
      const { signal } = request;
      arrived = [];
      setFailed(false);
      getPendingOrders(signal)
        .then((list) => setOrders(arrived.reduce(addOrder, list)))
        .catch(() => {
          if (!signal.aborted) setFailed(true);
        });
    }

    loadRef.current = load;
    load(); // Liste bağlantıyı beklemez; bağlantı kurulunca bir kez daha yüklenir.
    const disconnect = connectLive({
      events: {
        [HubEvents.ReceiveNewOrder]: (order: Order) => {
          onTablesChanged();
          arrived.push(order);
          setOrders((current) => current && addOrder(current, order));
        },
        [HubEvents.OrderStatusChanged]: ({ orderId, status }: OrderStatusChangedPayload) => {
          onTablesChanged();
          // Durumu değişmeden gelen olay düzeltmedir (Bölüm 7): kartın içeriği yenilenir.
          if (status === OrderStatus.PendingApproval) load();
          else settle(orderId);
        },
        [HubEvents.PaymentRecorded]: onTablesChanged,
        [HubEvents.PaymentCancelled]: onTablesChanged,
        [HubEvents.TableStatusChanged]: onTablesChanged,
        [HubEvents.WaiterCalled]: (call: WaiterCalledPayload) => {
          onWaiterCalled(call);
          onTablesChanged();
        },
      },
      onStatus: setOnline,
      onOnline: () => {
        load();
        onTablesChanged();
      },
    });

    return () => {
      request.abort();
      disconnect();
    };
  }, [settle, onTablesChanged, onWaiterCalled]);

  return {
    orders: orders && orders.filter((o) => !settled.includes(o.id)),
    online,
    failed,
    reload: () => loadRef.current(),
    settle,
  };
}

/** Siparişi geliş sırasına göre ekler; aynı sipariş listede varsa ikinci kez eklenmez. */
function addOrder(orders: Order[], order: Order): Order[] {
  return [...orders.filter((o) => o.id !== order.id), order].sort(byArrival);
}
