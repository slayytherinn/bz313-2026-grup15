import { act, render, screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type Order, type OrderStatus } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const masa3: Order = { ...pendingOrder, id: 43, tableNo: 3, createdAt: '2026-12-05T16:45:00Z' };

/** Kasiyer kasa ekranını açar; canlı bağlantı kurulana kadar beklenir. */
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
  await screen.findByText('Çevrim içi');
}

const card = (name: string) => screen.findByRole('article', { name });
const tables = () => screen.getAllByRole('article').map((c) => c.getAttribute('aria-label'));

function serverReturns(orders: Order[], reply: Promise<void> = Promise.resolve()) {
  server.use(http.get('/api/orders', async () => {
    await reply;
    return HttpResponse.json(orders);
  }));
}

/** Sunucu, Masa 7'nin siparişinin durumunu bütün kasalara bildirir. */
function masa7Becomes(status: OrderStatus) {
  act(() => fakeHub.current.emit(HubEvents.OrderStatusChanged, {
    orderId: pendingOrder.id, tableNo: 7, status, printStatus: null,
  }));
}

describe('Kasa · başka kasada sonuçlanan siparişler (H3)', () => {
  afterEach(() => sessionStorage.clear());

  it('H3 · Başka kasada onaylanan sipariş listeden düşer', async () => {
    // Verilen: iki sipariş onay bekliyor
    serverReturns([masa3, pendingOrder]);
    await openKasa();
    await card('Masa 7');

    // Ne zaman: başka bir kasa Masa 7'yi onaylar
    masa7Becomes('Approved');

    // O zaman: yalnızca Masa 3 kalır
    expect(tables()).toEqual(['Masa 3']);
  });

  it('H3 · Başka kasada reddedilen sipariş listeden düşer', async () => {
    // Verilen: iki sipariş onay bekliyor
    serverReturns([masa3, pendingOrder]);
    await openKasa();
    await card('Masa 7');

    // Ne zaman: başka bir kasa Masa 7'yi reddeder
    masa7Becomes('Rejected');

    // O zaman: yalnızca Masa 3 kalır
    expect(tables()).toEqual(['Masa 3']);
  });

  it('H3 · Liste yüklenirken sonuçlanan sipariş listeye girmez', async () => {
    // Verilen: iki siparişi de bekliyor gösteren yanıt yolda
    let reply!: () => void;
    serverReturns([masa3, pendingOrder], new Promise((resolve) => (reply = resolve)));
    await openKasa();

    // Ne zaman: yanıttan önce Masa 7 başka kasada onaylanır
    masa7Becomes('Approved');
    reply();

    // O zaman
    await card('Masa 3');
    expect(tables()).toEqual(['Masa 3']);
  });

  it('H3 · Başka kasada düzeltilen sipariş listede kalır, içeriği yenilenir', async () => {
    // Verilen: Masa 7'nin siparişi 215 TL
    await openKasa();
    await card('Masa 7');

    // Ne zaman: başka bir kasa ayranı çıkarır, sipariş hâlâ onay bekliyor
    serverReturns([{ ...pendingOrder, total: 180 }]);
    masa7Becomes('PendingApproval');

    // O zaman
    await waitFor(async () =>
      expect((await card('Masa 7')).querySelector('footer')).toHaveTextContent('180,00 TL'),
    );
  });

  it('H14 · Bağlantı koptuğunda oturum da geçersizse giriş sayfası açılır', async () => {
    // Verilen: ekran açıkken oturumun süresi doldu
    await openKasa();
    server.use(http.get('/api/auth/me', () => HttpResponse.json({ status: 401 }, { status: 401 })));

    // Ne zaman: canlı bağlantı kopar ve yeniden kurulamaz
    act(() => fakeHub.current.giveUp());

    // O zaman: ekran "Yeniden bağlanıyor"da kalmaz
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});
