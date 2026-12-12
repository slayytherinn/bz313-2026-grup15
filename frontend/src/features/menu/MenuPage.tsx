import { useEffect, useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  setTokenProvider,
  setUnauthorizedHandler,
} from '../../shared/api/client';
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
    let currentToken: string | null = null;

    setSession(null);
    setError('');
    setTokenProvider(() => currentToken);

    // Yalnızca güncel masa token'ı reddedilirse oturumu kapat.
    setUnauthorizedHandler((token) => {
      if (!active || token !== currentToken) return;

      currentToken = null;
      requestRef.current = null;
      setSession(null);
      setError('sessionExpired');
    });

    if (requestRef.current?.qrKey !== (qrKey ?? '')) {
      requestRef.current = {
        qrKey: qrKey ?? '',
        promise: openTableSession(qrKey ?? ''),
      };
    }

    requestRef.current.promise
      .then((result) => {
        if (!active) return;
        currentToken = result.tableSessionToken;
        setSession(result);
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
      currentToken = null;
      setTokenProvider(() => null);
            setUnauthorizedHandler(() => {});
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