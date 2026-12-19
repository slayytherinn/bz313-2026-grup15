import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder, staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { Order } from '../../shared/contract';
import { saveSession } from '../auth/session';
import { businessDay, formatDay } from '../reports/day';

const PAST = '/kasa/gecmis?gun=2026-12-05';
const approved: Order = { ...pendingOrder, status: 'Approved', printStatus: 'Printed' };
const [soup, ayran] = approved.items;

function open(path: string, username = 'kasa1') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

function ordersAre(...orders: Order[]) {
  server.use(http.get('/api/orders', () => HttpResponse.json(orders)));
}

/** Sunucudan istenen süzgeçleri toplar. */
function askedFilters() {
  const asked: Record<string, string>[] = [];
  server.use(http.get('/api/orders', ({ request }) => {
    asked.push(Object.fromEntries(new URL(request.url).searchParams));
    return HttpResponse.json([approved]);
  }));
  return asked;
}

const order = (name = '#0042') => screen.findByRole('listitem', { name });
const links = async () => within(await order()).getAllByRole('link').map((link) => link.getAttribute('href'));

async function filter(day: string, table = '') {
  fireEvent.change(await screen.findByLabelText('İş günü'), { target: { value: day } });
  fireEvent.change(screen.getByLabelText('Masa no (isteğe bağlı)'), { target: { value: table } });
  await userEvent.click(screen.getByRole('button', { name: 'Göster' }));
}

describe('Kasa · geçmiş siparişler (Bölüm 5.3)', () => {
  beforeEach(() => ordersAre(approved));
  afterEach(() => sessionStorage.clear());

  it.each(['kasa1', 'yonetici', 'garson1'])('B5.3 · Kasa ekranından açılır: %s', async (username) => {
    // Verilen: personel kasa ekranında
    open('/kasa', username);

    // Ne zaman: "Geçmiş siparişler"e basar
    await userEvent.click(await screen.findByRole('link', { name: 'Geçmiş siparişler' }));

    // O zaman
    expect(await order()).toBeInTheDocument();
  });

  it.each([
    ['saat, masa ve numara', '19.42 · Masa 7 · #0042'],
    ['ürünler', '2 × Mercimek Çorbası, 1 × Ayran'],
    ['durum', 'Onaylandı'],
    ['tutar', '215,00 TL'],
  ])('B5.3 · Siparişte yazar: %s', async (_name, text) => {
    // Verilen: Masa 7'nin onaylanmış siparişi var
    // Ne zaman: kasiyer o günün siparişlerini açar
    open(PAST);

    // O zaman
    expect(await order()).toHaveTextContent(text);
  });

  it.each([
    ['Rejected', 'Reddedildi'],
    ['Cancelled', 'İptal edildi'],
    ['PendingApproval', 'Onay bekliyor'],
  ] as const)('B2 · Siparişin durumu yazar: %s', async (status, text) => {
    // Verilen: siparişin durumu değişmiş
    ordersAre({ ...approved, status });

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await order()).toHaveTextContent(text);
  });

  it('B4-M10 · İptal edilmiş satır ürünlerde yazmaz', async () => {
    // Verilen: siparişten ayran çıkarılmış
    ordersAre({ ...approved, items: [soup, { ...ayran, isCancelled: true }] });

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await order()).not.toHaveTextContent('Ayran');
  });

  it('B4-M35 · Bütünüyle iptal edilmiş siparişin ürünleri yine yazar', async () => {
    // Verilen: siparişin bütün satırları iptal edilmiş
    ordersAre({ ...approved, status: 'Cancelled', items: approved.items.map((item) => ({ ...item, isCancelled: true })) });

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await order()).toHaveTextContent('2 × Mercimek Çorbası, 1 × Ayran');
  });

  it('B4-M36 · Siparişin adisyonu açılır', async () => {
    // Verilen: sipariş 310 numaralı adisyonda
    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await links()).toEqual(['/kasa/adisyon/310']);
  });

  it('B4-M22 · Bir kısmı aktarılmış siparişin iki adisyonu da açılır', async () => {
    // Verilen: ayran başka masanın 320 numaralı adisyonuna aktarılmış
    ordersAre({ ...approved, items: [soup, { ...ayran, billId: 320 }] });

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await links()).toEqual(['/kasa/adisyon/310', '/kasa/adisyon/320']);
  });

  it('B4-M22 · Aktarılan adisyonun bağlantısı ayrı adla yazar', async () => {
    // Verilen: bütün ürünler başka masanın adisyonuna aktarılmış
    ordersAre({ ...approved, items: approved.items.map((item) => ({ ...item, billId: 320 })) });

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(within(await order()).getByRole('link')).toHaveTextContent('Aktarıldığı adisyonu aç');
  });

  it('B5.3 · Adisyondan aynı günün ve masanın listesine dönülür', async () => {
    // Verilen: kasiyer Masa 7'nin 5 Aralık listesinden adisyonu açmış
    open(`${PAST}&masa=7`);
    await userEvent.click(within(await order()).getByRole('link', { name: 'Adisyonu aç' }));

    // Ne zaman: geri döner
    await userEvent.click(await screen.findByRole('link', { name: '← Geçmiş siparişler' }));

    // O zaman
    expect(await screen.findByRole('heading', { name: '05.12.2026 · Masa 7' })).toBeInTheDocument();
  });

  it('B5.3 · Sipariş yoksa "Sipariş bulunamadı." yazar', async () => {
    // Verilen: o gün sipariş yok
    ordersAre();

    // Ne zaman: kasiyer listeyi açar
    open(PAST);

    // O zaman
    expect(await screen.findByText('Sipariş bulunamadı.')).toBeInTheDocument();
  });

  it('B5.3 · Yüklenemeyen liste tekrar denenebilir', async () => {
    // Verilen: liste yüklenemedi
    server.use(http.get('/api/orders', () => new HttpResponse(null, { status: 500 }), { once: true }));
    open(PAST);

    // Ne zaman: kasiyer tekrar dener
    await userEvent.click(await screen.findByRole('button', { name: 'Tekrar dene' }));

    // O zaman
    expect(await order()).toBeInTheDocument();
  });

  it('H5 AC3 · Giriş yapmamış kişi giriş sayfasına yönlendirilir', async () => {
    // Verilen: oturum yok
    // Ne zaman: listenin adresi açılır
    render(
      <MemoryRouter initialEntries={[PAST]}>
        <AppRoutes />
      </MemoryRouter>,
    );

    // O zaman
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});

describe('Kasa · geçmiş siparişleri süzme (Bölüm 1, 5.3)', () => {
  afterEach(() => sessionStorage.clear());

  it('B1 · Gün seçilmemişse bugünün iş günü istenir', async () => {
    // Verilen: adreste gün yok
    const asked = askedFilters();

    // Ne zaman: kasiyer listeyi açar
    open('/kasa/gecmis');
    await order();

    // O zaman
    expect(asked).toEqual([{ date: businessDay(new Date()) }]);
  });

  it('B5.3 · Seçilen gün ve masa istenir', async () => {
    // Verilen: 5 Aralık'ın listesi açık
    const asked = askedFilters();
    open(PAST);
    await order();

    // Ne zaman: kasiyer 3 Aralık'ı ve Masa 7'yi seçer
    await filter('2026-12-03', '7');

    // O zaman
    await waitFor(() => expect(asked).toEqual([{ date: '2026-12-05' }, { date: '2026-12-03', tableNo: '7' }]));
  });

  it('B5.3 · Masa silinince bütün masalar istenir', async () => {
    // Verilen: Masa 7'nin listesi açık
    const asked = askedFilters();
    open(`${PAST}&masa=7`);
    await order();

    // Ne zaman: kasiyer masa numarasını siler
    await filter('2026-12-05');

    // O zaman
    await waitFor(() => expect(asked.at(-1)).toEqual({ date: '2026-12-05' }));
  });

  it.each(['0', '1000', 'abc'])('B1.3 · Adresteki geçersiz masa yok sayılır: %s', async (table) => {
    // Verilen: adreste geçersiz masa numarası var
    const asked = askedFilters();

    // Ne zaman: sayfa açılır
    open(`${PAST}&masa=${table}`);
    await order();

    // O zaman
    expect(asked).toEqual([{ date: '2026-12-05' }]);
  });

  it.each(['0', '1000', 'abc'])('B1.3 · Geçersiz masa numarası seçilemez: %s', async (table) => {
    // Verilen: liste açık
    open(PAST);

    // Ne zaman: kasiyer geçersiz numara yazar
    await filter('2026-12-05', table);

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Masa numarası 1–999 arasında olmalı.');
  });

  it('B5.3 · İleri bir gün seçilemez', async () => {
    // Verilen: liste açık
    open(PAST);

    // Ne zaman: kasiyer ileri bir gün seçer
    await filter('2999-01-01');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Bugün ya da geçmiş bir gün seçin.');
  });

  it('B5.3 · Gün değişince tek gün alanı kalır', async () => {
    // Verilen: bir günün siparişleri açık
    open(PAST);

    // Ne zaman: başka bir gün seçilir
    await filter('2026-12-04');

    // O zaman: eski günün formu ekranda kalmaz
    await screen.findByRole('heading', { name: formatDay('2026-12-04') });
    expect(screen.getAllByLabelText('İş günü')).toHaveLength(1);
  });

  it('B5.3 · Yeni liste gelene kadar önceki günün siparişi görünmez', async () => {
    // Verilen: 5 Aralık'ın siparişi ekranda; sonraki yanıt gelmiyor
    ordersAre(approved);
    open(PAST);
    await order();
    server.use(http.get('/api/orders', () => new Promise(() => {})));

    // Ne zaman: kasiyer 3 Aralık'ı seçer
    await filter('2026-12-03');
    await screen.findByRole('heading', { name: '03.12.2026' });

    // O zaman
    expect(screen.queryByRole('listitem', { name: '#0042' })).not.toBeInTheDocument();
  });
});
