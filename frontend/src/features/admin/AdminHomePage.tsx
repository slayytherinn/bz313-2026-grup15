// /yonetim · Yönetim ekranlarına bağlantılar. Yeni bir yönetim ekranı eklenince LINKS'e eklenir.

import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { AdminIcon } from './AdminIcon';
import './admin.css';
import './translations';

const LINKS = [
  { to: '/yonetim/kategoriler', label: 'categories' },
  { to: '/yonetim/masalar', label: 'tables' },
  { to: '/yonetim/urunler', label: 'products' },
  { to: '/yonetim/personel', label: 'staff' },
  { to: '/yonetim/rapor', label: 'daily' },
  { to: '/yonetim/iptaller', label: 'cancellations' },
  { to: '/kasa', label: 'kasa' },
] as const;

export function AdminHomePage() {
  const { t } = useTranslation('admin');
  return (
    <nav className="admin-home" aria-label={t('title')}>
      <h1>{t('title')}</h1>
      <ul>
        {LINKS.map(({ to, label }) => (
          <li key={to}><Link to={to}><AdminIcon name={label} />{t(label)}</Link></li>
        ))}
      </ul>
    </nav>
  );
}
