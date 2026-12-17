// Açık garson çağrıları (H7; docs/CONTRACT.md Bölüm 5.3). Ne zaman yenileneceğine KasaPage karar verir.
// Yükleme hatası ayrıca gösterilmez: aynı anda yüklenen masalar paneli hatayı yazar, canlı gelen çağrı yine görünür.

import { useCallback, useEffect, useRef, useState } from 'react';
import type { WaiterCalledPayload } from '../../shared/contract';
import { getWaiterCalls } from './api';

export interface WaiterCallList {
  calls: WaiterCalledPayload[];
  reload: () => void;
  /** Canlı gelen çağrıyı ekler; aynı çağrı ikinci kez eklenmez (H7 AC2). */
  add: (call: WaiterCalledPayload) => void;
  /** Kapatılan çağrıyı çıkarır; önceden başlamış bir yükleme onu geri getirmez. */
  settle: (callId: number) => void;
}

export function useWaiterCalls(): WaiterCallList {
  const [calls, setCalls] = useState<WaiterCalledPayload[]>([]);
  const [settled, setSettled] = useState<readonly number[]>([]);
  const [attempt, setAttempt] = useState(0);
  const reload = useCallback(() => setAttempt((n) => n + 1), []);
  const settle = useCallback((callId: number) => setSettled((ids) => [...ids, callId]), []);
  const requestRef = useRef<AbortController | null>(null);
  const add = useCallback((call: WaiterCalledPayload) => {
    requestRef.current?.abort(); // Çağrıdan önce istenen listenin yanıtı çağrıyı silmesin.
    setCalls((current) => [...current.filter(({ callId }) => callId !== call.callId), call]);
  }, []);

  useEffect(() => {
    const request = new AbortController();
    requestRef.current = request;
    const { signal } = request;
    getWaiterCalls(signal)
      .then((list) => {
        if (!signal.aborted) setCalls(list);
      })
      .catch(() => {}); // Önceki liste ekranda kalır.
    return () => request.abort();
  }, [attempt]);

  return { calls: calls.filter(({ callId }) => !settled.includes(callId)).sort(byTime), reload, add, settle };
}

/** En uzun bekleyen masa en üstte. */
function byTime(a: WaiterCalledPayload, b: WaiterCalledPayload): number {
  return Date.parse(a.createdAt) - Date.parse(b.createdAt) || a.callId - b.callId;
}
