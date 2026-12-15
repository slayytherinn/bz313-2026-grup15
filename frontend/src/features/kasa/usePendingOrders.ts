// Onay bekleyen siparişler: liste REST ile yüklenir, yeni siparişler canlı gelir (H5 AC1).
// Yeniden bağlanma ve bağlantı durumu (AC2) sonraki parçada eklenir.

import { useEffect, useState } from 'react';
import { getAuthToken } from '../../shared/api/client';
import { HubEvents, type Order } from '../../shared/contract';
import { createRealtimeConnection, startRealtime } from '../../shared/realtime/connection';
import { byArrival, getPendingOrders } from './api';

export function usePendingOrders(): Order[] | null {
  const [orders, setOrders] = useState<Order[] | null>(null);

  useEffect(() => {
    let active = true;
    let request = new AbortController();
    // Son yükleme başladıktan sonra canlı gelenler; yanıtta henüz olmayabilirler.
    let arrived: Order[] = [];

    function load() {
      request.abort();
      request = new AbortController();
      arrived = [];
      getPendingOrders(request.signal)
        .then((list) => setOrders(arrived.reduce(addOrder, list)))
        .catch(() => {}); // Yükleniyor ve hata durumları yeniden bağlanma parçasında (AC2) gelir.
    }

    const connection = createRealtimeConnection({ getToken: getAuthToken, onStatusChange: () => {} });
    connection.on(HubEvents.ReceiveNewOrder, (order: Order) => {
      arrived.push(order);
      setOrders((current) => current && addOrder(current, order));
    });

    load();
    // İlk yükleme ile bağlantının kurulması arasında gelen sipariş kaçmasın diye bir kez daha yüklenir.
    void startRealtime(connection, (status) => {
      if (active && status === 'online') load();
    });

    return () => {
      active = false;
      request.abort();
      void connection.stop();
    };
  }, []);

  return orders;
}

/** Siparişi geliş sırasına göre ekler; aynı sipariş listede varsa ikinci kez eklenmez. */
function addOrder(orders: Order[], order: Order): Order[] {
  return [...orders.filter((o) => o.id !== order.id), order].sort(byArrival);
}
