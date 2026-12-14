import { render, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

/** Kasiyer giriş yapmış gibi oturum saklar (sahte API bu token'ı tanır). */
function signedInAsCashier() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
}

/** Sunucunun bu testte döndüreceği bekleyen siparişler. */
function serverReturns(orders: unknown[]) {
  server.use(http.get('/api/orders', () => HttpResponse.json(orders)));
}

describe('Kasa · onay bekleyen siparişler (H5)', () => {
  afterEach(() => sessionStorage.clear());

  it('H5 · Bekleyen sipariş "Masa 7" etiketi ve "Onay bekliyor" durumuyla listelenir', async () => {
    // Verilen: kasiyer giriş yapmış, Masa 7'nin siparişi onay bekliyor
    signedInAsCashier();

    // Ne zaman: kasa ekranını açar
    renderAt('/kasa');

    // O zaman: sipariş masa numarası ve durumuyla listededir
    const card = await screen.findByRole('article', { name: 'Masa 7' });
    expect(within(card).getByText('Onay bekliyor')).toBeInTheDocument();
  });

  it('H5 · Kartta sipariş numarası, saat ve toplam görünür', async () => {
    signedInAsCashier();
    renderAt('/kasa');
    const card = await screen.findByRole('article', { name: 'Masa 7' });
    expect(within(card).getByText('#0042')).toBeInTheDocument();
    expect(within(card).getByText('19.42')).toBeInTheDocument(); // 16:42 UTC, İstanbul saati
    expect(within(card).getByText('215,00 TL')).toBeInTheDocument();
  });

  it('H5 AC2 · Siparişler geliş sırasıyla, en eski en üstte listelenir', async () => {
    // Verilen: sunucu siparişleri yeniden eskiye gönderir (Masa 3 daha sonra geldi)
    signedInAsCashier();
    serverReturns([
      { ...pendingOrder, id: 43, tableNo: 3, createdAt: '2026-12-05T16:45:00Z' },
      pendingOrder,
    ]);

    renderAt('/kasa');

    // O zaman: önce gelen Masa 7 en üsttedir
    await screen.findByRole('article', { name: 'Masa 7' });
    const tables = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(tables).toEqual(['Masa 7', 'Masa 3']);
  });

  it('H5 · Bekleyen sipariş yoksa "Onay bekleyen sipariş yok" yazar', async () => {
    signedInAsCashier();
    serverReturns([]);
    renderAt('/kasa');
    expect(await screen.findByText('Onay bekleyen sipariş yok.')).toBeInTheDocument();
  });

  it('H5 AC3 · Giriş yapmadan kasa adresi açılırsa siparişler görünmez, giriş sayfası açılır', async () => {
    // Verilen: giriş yapılmamış
    // Ne zaman: sipariş ekranının adresine gidilir
    renderAt('/kasa');

    // O zaman: giriş sayfası açılır, sipariş gösterilmez
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.queryByRole('article', { name: 'Masa 7' })).not.toBeInTheDocument();
  });
});
