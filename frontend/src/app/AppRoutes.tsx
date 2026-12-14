// Sayfa yolları. Yer tutucu sayfalar, ilgili özellik yazıldıkça gerçek ekranlarla değişir.
//   /masa/:qrKey  → müşteri menüsü (QR adresi, docs/CONTRACT.md Bölüm 1)  · C · Roaa
//   /giris        → personel girişi (H14)                                   · C · Sude
//   /kasa         → kasa ve salon (H3, H4, H5, H6, H17)                     · C · Sude
//   /yonetim      → yönetim paneli (menü: Roaa; masalar, personel, rapor: Sude)

import { Navigate, Route, Routes } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { MenuPage } from '../features/menu/MenuPage';

function Message({ textKey }: { textKey: 'notReady' | 'notFound' }) {
  const { t } = useTranslation('app');
  return (
    <main style={{ padding: 'var(--space-6)' }}>
      <p>{t(textKey)}</p>
    </main>
  );
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/giris" replace />} />
      <Route path="/masa/:qrKey" element={<MenuPage />} />
      <Route path="/giris" element={<Message textKey="notReady" />} />
      <Route path="/kasa/*" element={<Message textKey="notReady" />} />
      <Route path="/yonetim/*" element={<Message textKey="notReady" />} />
      <Route path="*" element={<Message textKey="notFound" />} />
    </Routes>
  );
}
