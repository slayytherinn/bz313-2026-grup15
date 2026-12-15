// Personel ekranlarının üst çubuğu: bölüm adı, giriş yapan kişi, rolü, dil ve "Çıkış yap".
// Ortak bilgisayarda yanlış hesapta kalındığı böylece fark edilir (#87).

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { LanguageSwitcher } from '../../shared/i18n/LanguageSwitcher';
import type { StaffArea } from './access';
import { useAuth } from './AuthProvider';
import './auth.css';

export function StaffLayout({ area, children }: { area: StaffArea | null; children: ReactNode }) {
  const { t } = useTranslation('auth');
  const { user, logout } = useAuth();

  return (
    <div className="staff-layout">
      <header className="staff-bar">
        <span className="staff-bar__brand">
          {t('brand')}
          {area && <span className="staff-bar__area"> · {t(`areas.${area}`)}</span>}
        </span>
        <div className="staff-bar__right">
          {user && (
            <span className="staff-bar__user">
              {user.fullName} · {t(`roles.${user.role}`)}
            </span>
          )}
          <LanguageSwitcher />
          <button type="button" className="staff-bar__logout" onClick={logout}>
            {t('logout')}
          </button>
        </div>
      </header>
      <main className="staff-main">{children}</main>
    </div>
  );
}
