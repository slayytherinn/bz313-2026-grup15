// Kendi dönüş bağlantısı olmayan yönetim sayfaları için "← Yönetim". Yan menü görünürken gizlenir (admin.css).

import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import './admin.css';
import './translations';

export function BackToAdmin() {
  const { t } = useTranslation('admin');
  return <Link className="admin-back back-to-admin" to="/yonetim">← {t('title')}</Link>;
}
