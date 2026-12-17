// /giris · Personel girişi (H14, #90).
// AC1: doğru bilgilerle giriş → role göre ekran açılır.
// AC2: yanlış parola → "Kullanıcı adı veya parola hatalı"; parola silinmez, göz düğmesiyle kontrol edilebilir.

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, parsePath, useLocation, useNavigate } from 'react-router-dom';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';
import { LanguageSwitcher } from '../../shared/i18n/LanguageSwitcher';
import { AREA_PATHS, areaOfPath, canAccess, homeArea } from './access';
import { ScreenAccessError, useAuth } from './AuthProvider';
import { PasswordInput } from './PasswordInput';
import type { StaffUser } from './session';
import './auth.css';

type ErrorKey = 'required' | 'invalidCredentials' | 'network' | 'screenAccess' | 'unknown';

/** Giriş ekranına korunan bir sayfadan gelindiyse, rol izin veriyorsa oraya dönülür. */
function targetAfterLogin(user: StaffUser, from: string | undefined): string {
  const area = from ? areaOfPath(parsePath(from).pathname ?? '') : null;
  if (from && area && canAccess(area, user.role)) return from;
  return AREA_PATHS[homeArea(user.role)];
}

function errorKeyOf(error: unknown): ErrorKey {
  if (isApiError(error, ErrorCodes.InvalidCredentials)) return 'invalidCredentials';
  if (error instanceof NetworkError) return 'network';
  if (error instanceof ScreenAccessError) return 'screenAccess';
  return 'unknown';
}

export function LoginPage() {
  const { t } = useTranslation('auth');
  const { status, user, login } = useAuth();
  const navigate = useNavigate();
  const from = (useLocation().state as { from?: string } | null)?.from;

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<ErrorKey | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (status === 'signedIn' && user && !submitting) {
    return <Navigate to={targetAfterLogin(user, from)} replace />;
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (submitting) return;
    if (!username.trim() || !password) {
      setError('required');
      return;
    }
    setError(null);
    setSubmitting(true);
    try {
      const signedIn = await login(username.trim(), password);
      navigate(targetAfterLogin(signedIn, from), { replace: true });
    } catch (caught) {
      setError(errorKeyOf(caught));
      setSubmitting(false);
    }
  }

  const passwordInvalid = error === 'invalidCredentials' || (error === 'required' && !password);
  const usernameInvalid = error === 'required' && !username.trim();

  return (
    <main className="auth-page">
      <LanguageSwitcher className="auth-page__lang" />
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
            aria-invalid={usernameInvalid || undefined}
            onChange={(e) => setUsername(e.target.value)}
          />
        </label>

        <PasswordInput
          label={t('password')}
          value={password}
          invalid={passwordInvalid}
          onChange={setPassword}
        />

        <button className="auth-submit" type="submit" disabled={submitting}>
          {submitting ? t('submitting') : t('submit')}
        </button>
      </form>
    </main>
  );
}
