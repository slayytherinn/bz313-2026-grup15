// /giris · Personel girişi (H14, #90).
// AC1: doğru bilgilerle giriş → role göre ekran açılır.
// AC2: yanlış parola → "Kullanıcı adı veya parola hatalı"; parola silinmez.

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, useNavigate } from 'react-router-dom';
import { isApiError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';
import { AREA_PATHS, homeArea } from './access';
import { useAuth } from './AuthProvider';
import './auth.css';

type ErrorKey = 'invalidCredentials' | 'unknown';

export function LoginPage() {
  const { t } = useTranslation('auth');
  const { status, user, login } = useAuth();
  const navigate = useNavigate();

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<ErrorKey | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (status === 'signedIn' && user && !submitting) {
    return <Navigate to={AREA_PATHS[homeArea(user.role)]} replace />;
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (submitting) return;
    setError(null);
    setSubmitting(true);
    try {
      const signedIn = await login(username.trim(), password);
      navigate(AREA_PATHS[homeArea(signedIn.role)], { replace: true });
    } catch (caught) {
      setError(isApiError(caught, ErrorCodes.InvalidCredentials) ? 'invalidCredentials' : 'unknown');
      setSubmitting(false);
    }
  }

  return (
    <main className="auth-page">
      <form className="auth-card" onSubmit={handleSubmit} noValidate aria-busy={submitting}>
        <h1 className="auth-card__brand">{t('brand')}</h1>
        <p className="auth-card__subtitle">{t('subtitle')}</p>

        {error && (
          <p className="auth-alert" role="alert">
            {t(`errors.${error}`)}
          </p>
        )}

        <label className="auth-field">
          <span>{t('username')}</span>
          <input
            name="username"
            autoComplete="username"
            autoCapitalize="none"
            spellCheck={false}
            value={username}
            onChange={(e) => setUsername(e.target.value)}
          />
        </label>

        <label className="auth-field">
          <span>{t('password')}</span>
          <input
            name="password"
            type="password"
            autoComplete="current-password"
            value={password}
            aria-invalid={error === 'invalidCredentials' || undefined}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>

        <button className="auth-submit" type="submit" disabled={submitting}>
          {submitting ? t('submitting') : t('submit')}
        </button>
      </form>
    </main>
  );
}
