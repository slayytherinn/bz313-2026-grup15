// Onay bekleyen siparişler: liste REST ile yüklenir, yeni siparişler canlı gelir (H5 AC1).
// Bağlantı koparsa yeniden bağlanılır ve kaçırılan siparişler için liste yeniden yüklenir (H5 AC2).
// Başka bir kasada sonuçlanan sipariş listeden kendiliğinden düşer (H3, #142).

import { useCallback, useEffect, useRef, useState } from 'react';
import { getAuthToken } from '../../shared/api/client';
import { HubEvents, OrderStatus, type Order, type OrderStatusChangedPayload } from '../../shared/contract';
import { createRealtimeConnection, startRealtime, type ConnectionStatus } from '../../shared/realtime/connection';
import { byArrival, checkSession, getPendingOrders } from './api';

/** Bağlantı hiç kurulamadıysa ya da SignalR denemeyi bıraktıysa bu kadar sonra yeniden denenir. */
export const RETRY_MS = 5_000;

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

export function usePendingOrders(): PendingOrders {
  const [orders, setOrders] = useState<Order[] | null>(null);
  const [online, setOnline] = useState<boolean | null>(null);
  const [failed, setFailed] = useState(false);
  const [settled, setSettled] = useState<readonly number[]>([]);
  const loadRef = useRef(() => {});
  const settle = useCallback((id: number) => setSettled((ids) => [...ids, id]), []);

  useEffect(() => {
    let active = true;
    let request = new AbortController();
    // Son yükleme başladıktan sonra canlı gelenler; yanıtta henüz olmayabilirler.
    let arrived: Order[] = [];
    let retry: ReturnType<typeof setTimeout> | undefined;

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

    function handleStatus(status: ConnectionStatus) {
      if (!active || status === 'connecting') return;
      setOnline(status === 'online');
      // Bağlantı yokken gelen siparişlerin olayı tekrar gönderilmez (Bölüm 7.2).
      if (status === 'online') load();
      if (status === 'offline') {
        checkSession();
        retry = setTimeout(connect, RETRY_MS);
      }
    }

    function connect() {
      void startRealtime(connection, handleStatus);
    }

    const connection = createRealtimeConnection({ getToken: getAuthToken, onStatusChange: handleStatus });
    connection.on(HubEvents.ReceiveNewOrder, (order: Order) => {
      arrived.push(order);
      setOrders((current) => current && addOrder(current, order));
    });
    connection.on(HubEvents.OrderStatusChanged, ({ orderId, status }: OrderStatusChangedPayload) => {
      // Durumu değişmeden gelen olay düzeltmedir (Bölüm 7): kartın içeriği yenilenir.
      if (status === OrderStatus.PendingApproval) load();
      else settle(orderId);
    });

    loadRef.current = load;
    load(); // Liste bağlantıyı beklemez; bağlantı kurulunca bir kez daha yüklenir.
    connect();

    return () => {
      active = false;
      clearTimeout(retry);
      request.abort();
      void connection.stop();
    };
  }, [settle]);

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
