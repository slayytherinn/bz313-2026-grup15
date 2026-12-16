// Tek adisyon: REST ile yüklenir (H4, #146). Canlı güncelleme sonraki parçada eklenir.

import { useEffect, useState } from 'react';
import { isApiError } from '../../shared/api/problem';
import type { Bill } from '../../shared/contract';
import { getBill } from './api';

interface BillState {
  /** Henüz yüklenmediyse null. */
  bill: Bill | null;
  error: 'notFound' | 'failed' | null;
}

export function useBill(id: string): BillState & { reload: () => void } {
  const [state, setState] = useState<BillState>({ bill: null, error: null });
  const [attempt, setAttempt] = useState(0);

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

  return { ...state, reload: () => setAttempt((n) => n + 1) };
}
