import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const APPROVE = '/api/orders/:id/approve';

/** Kasiyer kasa ekranını açar; Masa 7'nin onay bekleyen siparişi görünene kadar beklenir. */
async function openKasa() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
  render(
    <MemoryRouter initialEntries={['/kasa']}>
      <AppRoutes />
    </MemoryRouter>,
  );
  await screen.findByRole('article', { name: 'Masa 7' });
}

const masa7 = () => screen.queryByRole('article', { name: 'Masa 7' });
const approve = () => userEvent.click(screen.getByRole('button', { name: 'Onayla' }));

function approvalFails(status: number, code?: string, details?: unknown) {
  server.use(http.post(APPROVE, () => HttpResponse.json({ status, code, details }, { status })));
}

describe('Kasa · sipariş onaylama (H3)', () => {
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H3 AC1 · "Onayla" siparişin onayını sunucuya gönderir', async () => {
    // Verilen: Masa 7'nin siparişi onay bekliyor
    const approved: unknown[] = [];
    server.use(http.post(APPROVE, ({ params }) => {
      approved.push(params.id);
      return HttpResponse.json({ ...pendingOrder, status: 'Approved' });
    }));
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    await waitFor(() => expect(approved).toEqual([String(pendingOrder.id)]));
  });

  it('H3 AC1 · Onaylanan sipariş bekleyenler listesinden çıkar', async () => {
    // Verilen
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByText('Onay bekleyen sipariş yok.')).toBeInTheDocument();
  });

  it('H3 · Onay sürerken düğmeye yeniden basılamaz', async () => {
    // Verilen: sunucunun onay yanıtı gecikiyor
    server.use(http.post(APPROVE, () => new Promise<never>(() => {})));
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(screen.getByRole('button', { name: 'Onayla' })).toBeDisabled();
  });

  it('H3 · Onaydan önce başlamış yükleme, onaylanan siparişi geri getirmez', async () => {
    // Verilen: bağlantı kuruldu, siparişi hâlâ bekliyor gösteren yanıt yolda
    let connect!: () => void;
    let reply!: () => void;
    const connected = new Promise<void>((resolve) => (connect = resolve));
    const replied = new Promise<void>((resolve) => (reply = resolve));
    fakeHub.beforeStart = () => connected;
    await openKasa();
    server.use(http.get('/api/orders', async () => {
      await replied;
      return HttpResponse.json([pendingOrder, { ...pendingOrder, id: 43, tableNo: 3 }]);
    }));
    connect();
    await screen.findByText('Çevrim içi');

    // Ne zaman: sipariş onaylanır, sonra eski yanıt gelir
    await approve();
    await waitFor(() => expect(masa7()).not.toBeInTheDocument());
    reply();

    // O zaman: yanıt işlenir ama onaylanan sipariş dönmez
    await screen.findByRole('article', { name: 'Masa 3' });
    expect(masa7()).not.toBeInTheDocument();
  });

  it('H3 · Satılamayan ürün varsa adı gösterilir, sipariş listede kalır (409 PRODUCT_UNAVAILABLE)', async () => {
    // Verilen: siparişteki ayran tükendi
    approvalFails(409, 'PRODUCT_UNAVAILABLE', [{ productId: 201, productName: 'Ayran' }]);
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Şu an satılamayan ürün: Ayran');
    expect(masa7()).toBeInTheDocument();
  });

  it('H12 · Satılamayan ürünün adı seçili dilde görünür', async () => {
    // Verilen: ekran İngilizce, mercimek çorbası tükendi
    approvalFails(409, 'PRODUCT_UNAVAILABLE', [{ productId: 101, productName: 'Mercimek Çorbası' }]);
    await openKasa();
    await changeLanguage('en');

    // Ne zaman
    await userEvent.click(await screen.findByRole('button', { name: 'Approve' }));

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Lentil Soup');
  });

  it('H3 · Sipariş zaten sonuçlanmışsa listeden çıkar ve bildirilir (409 ORDER_NOT_PENDING)', async () => {
    // Verilen: siparişi başka bir kasa onayladı
    approvalFails(409, 'ORDER_NOT_PENDING');
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Masa 7 siparişi zaten sonuçlanmış');
    expect(masa7()).not.toBeInTheDocument();
  });

  it('H3 · Sipariş zaten sonuçlanmışsa liste yenilenir', async () => {
    // Verilen: ekran açıldıktan sonra başka kasa Masa 7'yi onayladı, Masa 3 sipariş verdi
    approvalFails(409, 'ORDER_NOT_PENDING');
    await openKasa();
    await screen.findByText('Çevrim içi');
    server.use(http.get('/api/orders', () => HttpResponse.json([{ ...pendingOrder, id: 43, tableNo: 3 }])));

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('article', { name: 'Masa 3' })).toBeInTheDocument();
  });

  it('H3 · Sunucu onayı reddederse hata gösterilir, sipariş listede kalır (403 FORBIDDEN_ROLE)', async () => {
    // Verilen
    approvalFails(403, 'FORBIDDEN_ROLE');
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Sipariş onaylanamadı');
    expect(masa7()).toBeInTheDocument();
  });

  it('H3 · Sunucuya ulaşılamazsa uyarılır ve yeniden denenebilir', async () => {
    // Verilen: bağlantı yok
    server.use(http.post(APPROVE, () => HttpResponse.error()));
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Sunucuya ulaşılamadı');
    expect(screen.getByRole('button', { name: 'Onayla' })).toBeEnabled();
  });

  it('H3 AC3 · Oturumu geçersiz olan onaylayamaz, giriş sayfası açılır (401)', async () => {
    // Verilen: ekran açıkken oturum geçersiz oldu
    approvalFails(401);
    await openKasa();

    // Ne zaman
    await approve();

    // O zaman
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});
