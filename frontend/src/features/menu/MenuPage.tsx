import { useEffect, useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { setTokenProvider } from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { openTableSession, type TableSession } from './session';
import './translations';

export function MenuPage() {
  const { qrKey } = useParams();
  const { t } = useTranslation('menu');

  const [session, setSession] = useState<TableSession | null>(null);
  const [error, setError] = useState('');

  const requestRef = useRef<{
  qrKey: string;
  promise: Promise<TableSession>;
} | null>(null);

  useEffect(() => {
    let active = true;

    setSession(null);
    setError('');
    setTokenProvider(() => null);

   if (requestRef.current?.qrKey !== (qrKey ?? '')) {
  requestRef.current = {
    qrKey: qrKey ?? '',
    promise: openTableSession(qrKey ?? ''),
  };
}

requestRef.current.promise

      .then((result) => {
        if (!active) return;
        setSession(result);
        setTokenProvider(() => result.tableSessionToken);
      })
      .catch((err: unknown) => {
        if (!active) return;
        setError(
          isApiError(err, 'TABLE_NOT_FOUND')
            ? 'tableNotFound'
            : 'connectionError'
        );
      });

    return () => {
      active = false;
      setTokenProvider(() => null);
    };
  }, [qrKey]);

  return (
    <main>
      {error ? (
        <p role="alert">{t(error)}</p>
      ) : session ? (
        <h1>{t('table')} {session.tableNo}</h1>
      ) : (
        <p>{t('loading')}</p>
      )}
    </main>
  );
}