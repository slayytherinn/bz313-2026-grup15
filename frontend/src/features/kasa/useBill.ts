// Tek adisyon: REST ile yüklenir; onu değiştiren bir olay gelince ve bağlantı dönünce yenilenir (H4, #146).

import { useCallback, useEffect, useState } from 'react';
import { isApiError } from '../../shared/api/problem';
import {
  HubEvents, type Bill, type Order, type PaymentCancelledPayload, type PaymentRecordedPayload, type Table,
} from '../../shared/contract';
import { getBill } from './api';
import { connectLive } from './live';

interface BillState {
  /** Henüz yüklenmediyse null. */
  bill: Bill | null;
  /** Son yüklemenin hatası; önceki adisyon ekranda kalır ama eski olabilir. */
  error: 'notFound' | 'failed' | null;
}

interface UseBill extends BillState {
  online: boolean | null;
  reload: () => void;
  /** Ödeme yanıtındaki güncel adisyonu hemen gösterir. */
  show: (bill: Bill) => void;
}

export function useBill(id: string): UseBill {
  const [state, setState] = useState<BillState>({ bill: null, error: null });
  const [online, setOnline] = useState<boolean | null>(null);
  const [attempt, setAttempt] = useState(0);
  const reload = useCallback(() => setAttempt((n) => n + 1), []);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    getBill(id, signal)
      .then((bill) => {
        if (!signal.aborted) setState({ bill, error: null });
      })
      .catch((caught: unknown) => {
        // Sayı olmayan adreste 404 yanıtının gövdesi ve kodu yoktur; bu yüzden durum koduna bakılır.
        const error = isApiError(caught) && caught.status === 404 ? 'notFound' : 'failed';
        if (!signal.aborted) setState((current) => ({ ...current, error }));
      });
    return () => request.abort();
  }, [id, attempt]);

  useEffect(() => {
    function reloadIfMine({ billId }: { billId: number }) {
      if (String(billId) === id) reload();
    }
    return connectLive({
      events: {
        [HubEvents.PaymentRecorded]: (payment: PaymentRecordedPayload) => reloadIfMine(payment),
        [HubEvents.PaymentCancelled]: (payment: PaymentCancelledPayload) => reloadIfMine(payment),
        [HubEvents.ReceiveNewOrder]: (order: Order) => reloadIfMine(order),
        // Veride adisyon numarası yok; aktarılmış satır başka masanın siparişinden de olabilir: hepsinde yenilenir.
        [HubEvents.OrderStatusChanged]: reload,
        // Başka kasada yapılan aktarma yalnızca bu olayla bildirilir. Boşalan masanın adisyonu bu olabilir.
        [HubEvents.TableStatusChanged]: ({ openBillId }: Table) => {
          if (openBillId === null || String(openBillId) === id) reload();
        },
      },
      onStatus: setOnline,
      onOnline: reload,
    });
  }, [id, reload]);

  function show(bill: Bill) {
    setState({ bill, error: null });
    reload(); // Yolda daha eski bir yükleme varsa iptal olur, yenisi başlar.
  }

  return { ...state, online, reload, show };
}
