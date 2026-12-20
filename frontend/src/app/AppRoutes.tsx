// Sayfa yolları. Yer tutucu sayfalar, ilgili özellik yazıldıkça gerçek ekranlarla değişir.
//   /masa/:qrKey  → müşteri menüsü (QR adresi, docs/CONTRACT.md Bölüm 1)  · C · Roaa
//   /giris        → personel girişi (H14)                                   · C · Sude
//   /kasa         → kasa ve salon (H3, H4, H5, H6, H17)                     · C · Sude
//   /yonetim      → yönetim paneli (menü: Roaa; masalar, personel, rapor: Sude)

import { Navigate, Outlet, Route, Routes } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AdminHomePage } from '../features/admin/AdminHomePage';
import { BackToAdmin } from '../features/admin/BackToAdmin';
import { AuthProvider } from '../features/auth/AuthProvider';
import { LoginPage } from '../features/auth/LoginPage';
import { RequireRole } from '../features/auth/RequireRole';
import { BillPage } from '../features/kasa/BillPage';
import { KasaPage } from '../features/kasa/KasaPage';
import { PastOrdersPage } from '../features/kasa/PastOrdersPage';
import '../features/auth/translations';
import { ProductList } from '../features/products/ProductList';
import { MenuPage } from '../features/menu/MenuPage';
import { CategoryPage } from '../features/categories/CategoryPage';
import { OrderHistoryPage } from '../features/orderHistory/OrderHistoryPage';
import { CancellationsPage } from '../features/reports/CancellationsPage';
import { DailyReportPage } from '../features/reports/DailyReportPage';
import { StaffPage } from '../features/staff/StaffPage';
import { TableQrPage } from '../features/tables/TableQrPage';
import { TablesPage } from '../features/tables/TablesPage';

function Message({ textKey }: { textKey: 'notReady' | 'notFound' }) {
  const { t } = useTranslation('app');
  return (
    <main style={{ padding: 'var(--space-6)' }}>
      <p>{t(textKey)}</p>
    </main>
  );
}

function StaffSession() {
  return (
    <AuthProvider>
      <Outlet />
    </AuthProvider>
  );
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/giris" replace />} />
      <Route path="/masa/:qrKey" element={<MenuPage />} />
      {/* Personel oturumu yalnızca personel ekranlarını sarar; müşteri menüsü masa oturumunu kullanır. */}
      <Route element={<StaffSession />}>
        <Route path="/giris" element={<LoginPage />} />
        <Route
          path="/kasa/adisyon/:billId"
          element={
            <RequireRole area="kasa">
              <BillPage />
            </RequireRole>
          }
        />
        <Route
          path="/kasa/gecmis"
          element={
            <RequireRole area="kasa">
              <PastOrdersPage />
            </RequireRole>
          }
        />
        <Route
          path="/kasa/*"
          element={
            <RequireRole area="kasa">
              <KasaPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/kategoriler"
          element={
            <RequireRole area="yonetim">
              <BackToAdmin />
              <CategoryPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/siparis/:orderId/gecmis"
          element={
            <RequireRole area="yonetim">
              <OrderHistoryPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/urunler"
          element={
            <RequireRole area="yonetim">
              <BackToAdmin />
              <ProductList staff />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim"
          element={
            <RequireRole area="yonetim">
              <AdminHomePage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/masalar"
          element={
            <RequireRole area="yonetim">
              <TablesPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/masalar/:tableId/qr"
          element={
            <RequireRole area="yonetim">
              <TableQrPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/personel"
          element={
            <RequireRole area="yonetim">
              <StaffPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/rapor"
          element={
            <RequireRole area="yonetim">
              <DailyReportPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/iptaller"
          element={
            <RequireRole area="yonetim">
              <CancellationsPage />
            </RequireRole>
          }
        />
        <Route
          path="/yonetim/*"
          element={
            <RequireRole area="yonetim">
              <Message textKey="notReady" />
            </RequireRole>
          }
        />
      </Route>
      <Route path="*" element={<Message textKey="notFound" />} />
    </Routes>
  );
}
