// Seçilen ürünlerin tutarı: ön yüz hesaplamaz, sunucudan alır (docs/CONTRACT.md Bölüm 5.3, payment-quote).

import { useEffect, useState } from 'react';
import { isApiError } from '../../shared/api/problem';
import { ErrorCodes, type PaymentItem } from '../../shared/contract';
import { quotePayment } from './api';

interface Result {
  /** Hangi seçimin yanıtı; seçim değişince eski tutar gösterilmez. */
  selection: string;
  amount: number | null;
  error: 'notPayable' | 'quoteFailed' | null;
}

/** onStale sabit bir işlev olmalıdır; seçilen ürünler artık ödenemiyorsa çağrılır. */
export function useQuote(billId: number, items: PaymentItem[], onStale: () => void) {
  const [result, setResult] = useState<Result | null>(null);
  const [attempt, setAttempt] = useState(0);
  const selection = JSON.stringify(items);

  useEffect(() => {
    const selected = JSON.parse(selection) as PaymentItem[];
    if (selected.length === 0) return;
    const request = new AbortController();
    const { signal } = request;
    quotePayment(billId, selected, signal)
      .then(({ amount }) => {
        if (!signal.aborted) setResult({ selection, amount, error: null });
      })
      .catch((error: unknown) => {
        if (signal.aborted) return;
        const stale = isApiError(error, ErrorCodes.OrderItemNotPayable) || isApiError(error, ErrorCodes.BillClosed);
        setResult({ selection, amount: null, error: stale ? 'notPayable' : 'quoteFailed' });
        if (stale) onStale();
      });
    return () => request.abort();
  }, [billId, selection, attempt, onStale]);

  const current = result?.selection === selection ? result : null;
  return {
    amount: current?.amount ?? null,
    error: current?.error ?? null,
    retry: () => setAttempt((n) => n + 1),
  };
}
