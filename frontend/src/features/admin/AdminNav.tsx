// Bilgisayarda yönetim sayfalarının solundaki menü. Dar ekranda gizlenir; orada "← Yönetim" bağlantısı kullanılır.

import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router-dom';
import { AdminIcon } from './AdminIcon';
import './admin.css';
import './translations';

/** paths: bağlantının seçili göründüğü adresler. */
const ITEMS = [
  { to: '/yonetim/kategoriler', label: 'categories', icon: 'categories', paths: ['/yonetim/kategoriler'] },
  { to: '/yonetim/masalar', label: 'tables', icon: 'tables', paths: ['/yonetim/masalar'] },
  { to: '/yonetim/urunler', label: 'products', icon: 'products', paths: ['/yonetim/urunler'] },
  { to: '/yonetim/personel', label: 'staff', icon: 'staff', paths: ['/yonetim/personel'] },
  { to: '/yonetim/rapor', label: 'reports', icon: 'daily', paths: ['/yonetim/rapor', '/yonetim/iptaller', '/yonetim/siparis'] },
  { to: '/kasa', label: 'kasa', icon: 'kasa', paths: [] as string[] },
] as const;

export function AdminNav() {
  const { t } = useTranslation('admin');
  const { pathname } = useLocation();
  return (
    <nav className="admin-nav" aria-label={t('title')}>
      {ITEMS.map(({ to, label, icon, paths }) => (
        <Link key={to} to={to} aria-current={paths.some((path) => pathname.startsWith(path)) ? 'page' : undefined}>
          <AdminIcon name={icon} />
          {t(label)}
        </Link>
      ))}
    </nav>
  );
}
