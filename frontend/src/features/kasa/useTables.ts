// Masalar ve açık adisyon özetleri (docs/CONTRACT.md Bölüm 5.3, GET /api/tables). Ne zaman yenileneceğine KasaPage karar verir.

import { useCallback, useEffect, useState } from 'react';
import type { Table } from '../../shared/contract';
import { getTables } from './api';

export interface Tables {
  /** Henüz yüklenmediyse null. */
  tables: Table[] | null;
  /** Son yükleme başarısız oldu; önceki liste varsa eski olabilir. */
  failed: boolean;
  reload: () => void;
}

export function useTables(): Tables {
  const [state, setState] = useState<Omit<Tables, 'reload'>>({ tables: null, failed: false });
  const [attempt, setAttempt] = useState(0);
  const reload = useCallback(() => setAttempt((n) => n + 1), []);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    getTables(signal)
      .then((tables) => {
        if (!signal.aborted) setState({ tables, failed: false });
      })
      .catch(() => {
        if (!signal.aborted) setState((current) => ({ ...current, failed: true }));
      });
    return () => request.abort();
  }, [attempt]);

  return { ...state, reload };
}
