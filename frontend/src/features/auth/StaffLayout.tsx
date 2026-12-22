// Personel ekranlarının üst çubuğu: bölüm adı, giriş yapan kişi, rolü, dil ve "Çıkış yap".
// Yönetici kasa ekranlarından yönetime buradan döner.
// Ortak bilgisayarda yanlış hesapta kalındığı böylece fark edilir (#87).

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router-dom';
import { LanguageSwitcher } from '../../shared/i18n/LanguageSwitcher';
import { AdminNav } from '../admin/AdminNav';
import { AREA_PATHS, canAccess, type StaffArea } from './access';
import { useAuth } from './AuthProvider';
import { PageErrorBoundary } from './PageErrorBoundary';
import './auth.css';

export function StaffLayout({ area, children }: { area: StaffArea | null; children: ReactNode }) {
  const { t } = useTranslation('auth');
  const { user, logout } = useAuth();
  // Yönetim ana sayfası zaten bağlantı listesidir; menü diğer sayfalarda çıkar.
  const { pathname, search } = useLocation();
  const showNav = pathname !== AREA_PATHS.yonetim && area === 'yonetim';

  return (
    <div className="staff-layout">
      <header className="staff-bar">
        <span className="staff-bar__brand">
          {t('brand')}
          {area && <span className="staff-bar__area"> · {t(`areas.${area}`)}</span>}
        </span>
        <div className="staff-bar__meta">
          {area === 'kasa' && user && canAccess('yonetim', user.role) && (
            <Link className="staff-bar__link" to={AREA_PATHS.yonetim}>{t('denied.back.yonetim')}</Link>
          )}
          {user && (
            <span className="staff-bar__user">
              {user.fullName} · {t(`roles.${user.role}`)}
            </span>
          )}
        </div>
        <div className="staff-bar__tools">
          <LanguageSwitcher />
          <button type="button" className="staff-bar__logout" onClick={logout}>
            {t('logout')}
          </button>
        </div>
      </header>
      <div className="staff-body">
        {showNav && <AdminNav />}
        <main className="staff-main">
          <PageErrorBoundary area={area} address={pathname + search}>{children}</PageErrorBoundary>
        </main>
      </div>
    </div>
  );
}
