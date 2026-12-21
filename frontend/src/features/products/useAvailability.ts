import { useEffect, useEffectEvent, useState } from 'react';
import { getAuthToken } from '../../shared/api/client';
import { HubEvents, type OrderStatusChangedPayload } from '../../shared/contract';
import { createRealtimeConnection, startRealtime } from '../../shared/realtime/connection';

// B7 · isAvailable tek başına menü, paket ve tükendi durumlarını ayıramaz.
// Değişiklikleri düzenleme veya sipariş gönderimi tamamlanınca REST'ten al.
export function useAvailability(paused: boolean, orders?: {
  changed: (event: OrderStatusChangedPayload) => void;
  reconnect: () => void;
}) {
  const trackOrders = !!orders;
  const changed = useEffectEvent((event: OrderStatusChangedPayload) => orders?.changed(event));
  const refreshOrders = useEffectEvent(() => orders?.reconnect());
  const [revision, setRevision] = useState(0);
  const [pending, setPending] = useState(false);
  useEffect(() => {
    if (import.meta.env.VITE_USE_MOCKS === 'true') return;
    let active = true;
    const notify = () => { if (active) setPending(true); };
    const reconnected = () => {
      if (!active) return;
      notify();
      refreshOrders();
    };
    let retry: number | undefined;
    function reconnect() {
      if (!active || retry === undefined) return;
      window.clearTimeout(retry);
      retry = undefined;
      void startRealtime(connection, status => {
        onStatusChange(status);
        if (status === 'online') reconnected();
      });
    }
    function onStatusChange(status: string) {
      if (active && status === 'offline' && retry === undefined) {
        retry = window.setTimeout(reconnect, 30000);
      }
    }
    const connection = createRealtimeConnection({ getToken: getAuthToken, onStatusChange, onReconnected: reconnected });
    connection.on(HubEvents.ProductAvailabilityChanged, notify);
    if (trackOrders) connection.on(HubEvents.OrderStatusChanged, event => {
      if (active) changed(event);
    });
    window.addEventListener('online', reconnect);
    void startRealtime(connection, onStatusChange);
    return () => {
      active = false;
      window.clearTimeout(retry);
      window.removeEventListener('online', reconnect);
      void connection.stop();
    };
  }, [trackOrders]);
  useEffect(() => {
    if (pending && !paused) {
      setPending(false);
      setRevision(n => n + 1);
    }
  }, [pending, paused]);
  return revision;
}
