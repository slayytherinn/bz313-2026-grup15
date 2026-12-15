import { MenuContent } from './MenuContent';
import { LanguageSwitcher } from '../../shared/i18n/LanguageSwitcher';
import { useEffect, useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import {
  setTokenProvider,
  setUnauthorizedHandler,
} from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';
import {
  openTableSession,
  loadTableSession,
  saveTableSession,
  clearTableSession,
  type TableSession,
} from './session';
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
    const key = qrKey ?? '';

    setSession(null);
    setError('');
    setTokenProvider(() => currentToken);

    // Yalnızca güncel masa token'ı reddedilirse oturumu kapat.
    setUnauthorizedHandler((token) => {
      if (!active || token !== currentToken) return;

      currentToken = null;
      requestRef.current = null;
      clearTableSession();
      setSession(null);
      setError('sessionExpired');
    });

    if (requestRef.current?.qrKey !== key) {
      const stored = loadTableSession(key);

      requestRef.current = {
        qrKey: key,
        promise: stored
          ? Promise.resolve(stored)
          : openTableSession(key),
      };
    }

    requestRef.current.promise
      .then((result) => {
        if (!active) return;

        currentToken = result.tableSessionToken;
        saveTableSession(key, result);
        setSession(result);
      })
      .catch((err: unknown) => {
        if (!active) return;

        requestRef.current = null;
        setError(
          isApiError(err, ErrorCodes.TableNotFound)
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
    <main className="menu-page">
      {error ? (
        <p role="alert">{t(error)}</p>
      ) : session ? (
        <>
          <header className="menu-header">
            <div>
              <h1>Kroren Restaurant</h1>
              <h2>{t('table')} {session.tableNo}</h2>
            </div>
            <LanguageSwitcher />
          </header>

          <MenuContent key={session.tableSessionToken} />
        </>
      ) : (
        <p>{t('loading')}</p>
      )}
    </main>
  );
}
