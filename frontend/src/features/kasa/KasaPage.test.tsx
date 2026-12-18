import { act, render, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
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
  afterEach(async () => {
    sessionStorage.clear();
    vi.useRealTimers();
    await changeLanguage('tr');
  });

  /** Kasiyer kasa ekranını açar; Masa 7'nin kartı görünene kadar beklenir. */
  async function openMasa7() {
    signedInAsCashier();
    renderAt('/kasa');
    return screen.findByRole('article', { name: 'Masa 7' });
  }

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
    // Verilen: 16:42 UTC'de gelen 42 numaralı, 215 TL'lik sipariş
    signedInAsCashier();

    // Ne zaman: kasiyer kasa ekranını açar
    renderAt('/kasa');

    // O zaman: üçü de kartta yazar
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

    // Ne zaman: kasiyer kasa ekranını açar
    renderAt('/kasa');

    // O zaman: önce gelen Masa 7 en üsttedir
    await screen.findByRole('article', { name: 'Masa 7' });
    const tables = screen.getAllByRole('article').map((card) => card.getAttribute('aria-label'));
    expect(tables).toEqual(['Masa 7', 'Masa 3']);
  });

  it('H5 · Bekleyen sipariş yoksa "Onay bekleyen sipariş yok" yazar', async () => {
    // Verilen: onay bekleyen sipariş yok
    signedInAsCashier();
    serverReturns([]);

    // Ne zaman: kasiyer kasa ekranını açar
    renderAt('/kasa');

    // O zaman: bunu bildiren not yazar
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

  it('H5 · Kartta ürünler adetleri ve satır tutarlarıyla görünür', async () => {
    // Verilen: Masa 7 iki Mercimek (Limonsuz) ve bir Ayran sipariş etti
    // Ne zaman: kasiyer kasa ekranını açar
    const card = await openMasa7();

    // O zaman: her satırda adet, ad ve tutar vardır
    const lines = within(card).getAllByRole('listitem').map((li) => li.textContent);
    expect(lines).toEqual(['2Mercimek Çorbası− Limon180,00 TL', '1Ayran35,00 TL']);
  });

  it('H5 · Müşterinin çıkardığı malzeme ürünün altında görünür', async () => {
    // Verilen: Masa 7 Mercimek'ten Limon'u çıkarttı
    // Ne zaman: kasiyer kasa ekranını açar
    const card = await openMasa7();

    // O zaman: çıkarılan malzeme yazar
    expect(within(card).getByText('− Limon')).toBeInTheDocument();
  });

  it('H5 · Müşteri notu kartta görünür', async () => {
    // Verilen: Masa 7 siparişine not yazdı
    // Ne zaman: kasiyer kasa ekranını açar
    const card = await openMasa7();

    // O zaman: not kartta yazar
    expect(within(card).getByText('“Çorbalar sıcak olsun.”')).toBeInTheDocument();
  });

  it('H12 · Ürün adları seçili dilde görünür', async () => {
    // Verilen: kasiyer İngilizceyi seçmiş
    await changeLanguage('en');
    signedInAsCashier();

    // Ne zaman: kasa ekranını açar
    renderAt('/kasa');

    // O zaman: ürün adı İngilizcedir
    const card = await screen.findByRole('article', { name: 'Table 7' });
    expect(within(card).getByText('Lentil Soup')).toBeInTheDocument();
  });

  it('H5 · İptal edilmiş satır tutarı yerine "İptal" yazar', async () => {
    // Verilen: siparişteki Ayran iptal edilmiş
    signedInAsCashier();
    const [lentil, ayran] = pendingOrder.items;
    serverReturns([{ ...pendingOrder, items: [lentil, { ...ayran, isCancelled: true }] }]);

    // Ne zaman: kasiyer kasa ekranını açar
    renderAt('/kasa');

    // O zaman: Ayran satırında tutar değil "İptal" yazar
    const card = await screen.findByRole('article', { name: 'Masa 7' });
    const ayranLine = within(card).getAllByRole('listitem')[1];
    expect(ayranLine).toHaveTextContent('İptal');
    expect(ayranLine).not.toHaveTextContent('35,00 TL');
  });

  it('H5 · Başlıkta onay bekleyen sipariş sayısı görünür', async () => {
    // Verilen: iki sipariş onay bekliyor
    signedInAsCashier();
    serverReturns([pendingOrder, { ...pendingOrder, id: 43, tableNo: 3 }]);

    // Ne zaman: kasiyer kasa ekranını açar
    renderAt('/kasa');

    // O zaman: başlıkta 2 yazar
    const title = await screen.findByRole('heading', { level: 1 });
    expect(await within(title).findByText('2')).toBeInTheDocument();
  });

  it('H5 · Siparişin kaç dakika önce geldiği görünür', async () => {
    // Verilen: saat 16:47 UTC; sipariş 16:42 UTC'de geldi
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-12-05T16:47:30Z'));

    // Ne zaman: kasiyer kasa ekranını açar
    const card = await openMasa7();

    // O zaman: aradaki beş dakika yazar
    expect(within(card).getByText('5 dk önce')).toBeInTheDocument();
  });

  it('H5 · "… dk önce" yazısı sayfa yenilenmeden ilerler', async () => {
    // Verilen: kasa ekranı açık, sipariş beş dakika önce geldi
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
    vi.setSystemTime(new Date('2026-12-05T16:47:30Z'));
    const card = await openMasa7();
    expect(within(card).getByText('5 dk önce')).toBeInTheDocument();

    // Ne zaman: yarım dakika geçer (saat 16:48:00)
    act(() => vi.advanceTimersByTime(30_000));

    // O zaman: yazı kendiliğinden ilerler
    expect(within(card).getByText('6 dk önce')).toBeInTheDocument();
  });
});
