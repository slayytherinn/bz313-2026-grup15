// Korunan ekran bölümleri (H14 AC3, #87).
// - Giriş yoksa: giriş ekranına gönderir, girişten sonra aynı adrese (seçili gün gibi seçimlerle) dönülür.
// - Rol yetmiyorsa: aynı adreste "Erişim yok" gösterir (giriş ekranına dönmez,
//   çünkü kullanıcı zaten giriş yapmıştır).

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { AREA_PATHS, canAccess, homeArea, type StaffArea } from './access';
import { useAuth } from './AuthProvider';
import { StaffLayout } from './StaffLayout';
import './auth.css';

export function RequireRole({ area, children }: { area: StaffArea; children: ReactNode }) {
  const { t } = useTranslation('auth');
  const { status, user } = useAuth();
  const location = useLocation();

  if (status === 'checking') {
    return (
      <p className="auth-checking" role="status">
        {t('checking')}
      </p>
    );
  }

  if (status === 'signedOut' || !user) {
    return <Navigate to="/giris" replace state={{ from: location.pathname + location.search }} />;
  }

  if (!canAccess(area, user.role)) {
    return (
      <StaffLayout area={null}>
        <AccessDenied />
      </StaffLayout>
    );
  }

  return <StaffLayout area={area}>{children}</StaffLayout>;
}

function AccessDenied() {
  const { t } = useTranslation('auth');
  const { user } = useAuth();
  const navigate = useNavigate();
  const home = homeArea(user!.role);

  return (
    <section className="auth-denied" aria-labelledby="auth-denied-title">
      <h1 id="auth-denied-title">{t('denied.title')}</h1>
      <p>{t('denied.message')}</p>
      <button type="button" className="auth-secondary" onClick={() => navigate(AREA_PATHS[home])}>
        {t(`denied.back.${home}`)}
      </button>
    </section>
  );
}
