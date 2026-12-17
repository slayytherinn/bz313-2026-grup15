// Seçilen günün raporunu yükler. Gün değişince ekran yeniden kurulur; önceki günün tutarları görünmez.

import { useCallback, useEffect, useState } from 'react';
import { isApiError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';

/** load değişmeyen bir işlev olmalıdır, yoksa rapor sürekli yeniden yüklenir. */
export function useReport<T>(load: (day: string, signal: AbortSignal) => Promise<T>, day: string) {
  const [report, setReport] = useState<T | null>(null);
  const [error, setError] = useState<'invalidDay' | 'loadFailed' | null>(null);
  const [attempt, setAttempt] = useState(0);
  const reload = useCallback(() => setAttempt((count) => count + 1), []);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    load(day, signal)
      .then((loaded) => {
        if (signal.aborted) return;
        setReport(loaded);
        setError(null);
      })
      .catch((caught: unknown) => {
        if (signal.aborted) return;
        setError(isApiError(caught, ErrorCodes.ValidationFailed) ? 'invalidDay' : 'loadFailed');
      });
    return () => request.abort();
  }, [load, day, attempt]);

  return { report, error, reload };
}
