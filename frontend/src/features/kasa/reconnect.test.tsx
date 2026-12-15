import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { Order } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';
import { RETRY_MS } from './usePendingOrders';

const masa3: Order = { ...pendingOrder, id: 43, tableNo: 3, createdAt: '2026-12-05T16:45:00Z' };
const masa5: Order = { ...pendingOrder, id: 44, tableNo: 5, createdAt: '2026-12-05T16:46:00Z' };

/** Kasiyer giriş yapmış olarak kasa ekranını açar. */
function openKasa() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
  return render(
    <MemoryRouter initialEntries={['/kasa']}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

/** Kasa ekranını açar; liste ve canlı bağlantı hazır olana kadar bekler. */
async function openOnlineKasa() {
  openKasa();
  await screen.findByText('Çevrim içi');
  await card('Masa 7');
}

function serverReturns(orders: Order[]) {
  server.use(http.get('/api/orders', () => HttpResponse.json(orders)));
}

function serverFails() {
  server.use(http.get('/api/orders', () => HttpResponse.json({}, { status: 500 })));
}

const card = (name: string) => screen.findByRole('article', { name });
const tables = () => screen.getAllByRole('article').map((c) => c.getAttribute('aria-label'));
const noConnection = () => Promise.reject(new Error('bağlantı yok'));

describe('Kasa · yeniden bağlanma (H5 AC2)', () => {
  // Yalnız bekleme süresi ileri sarılır; diğer zamanlayıcılar gerçek kalır.
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'], shouldAdvanceTime: true });
  });
  afterEach(() => {
    vi.useRealTimers();
    sessionStorage.clear();
  });

  it('H5 AC2 · Bağlantı kopunca "Yeniden bağlanıyor" uyarısı görünür', async () => {
    // Verilen: kasa ekranı çevrim içi
    await openOnlineKasa();

    // Ne zaman: bağlantı kopar
    act(() => fakeHub.current.drop());

    // O zaman
    expect(screen.getByRole('status')).toHaveTextContent('Yeniden bağlanıyor');
  });

  it('H5 AC2 · Bağlantı geri gelince "Çevrim içi" görünür', async () => {
    // Verilen: bağlantı kopmuş
    await openOnlineKasa();
    act(() => fakeHub.current.drop());

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    expect(screen.getByRole('status')).toHaveTextContent('Çevrim içi');
  });

  it('H5 AC2 · Bağlantı yokken gelen iki sipariş, bağlantı dönünce geliş sırasıyla listelenir', async () => {
    // Verilen: bağlantı kopukken Masa 3 ve Masa 5 sipariş verdi
    await openOnlineKasa();
    act(() => fakeHub.current.drop());
    serverReturns([masa5, masa3, pendingOrder]);

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman: ikisi de kaybolmadan, geliş sırasıyla görünür
    await card('Masa 5');
    expect(tables()).toEqual(['Masa 7', 'Masa 3', 'Masa 5']);
  });

  it('H5 AC2 · İlk bağlantı kurulamazsa yeniden denenir', async () => {
    // Verilen: ekran açılırken canlı bağlantı kurulamadı
    fakeHub.beforeStart = noConnection;
    openKasa();
    await screen.findByText('Yeniden bağlanıyor');

    // Ne zaman: sunucu düzelir ve bekleme süresi geçer
    fakeHub.beforeStart = async () => {};
    await act(() => vi.advanceTimersByTimeAsync(RETRY_MS));

    // O zaman
    expect(await screen.findByText('Çevrim içi')).toBeInTheDocument();
  });

  it('H5 AC2 · Uzun kesintide de bağlanma denemesi bırakılmaz', async () => {
    // Verilen: kesinti uzadı, SignalR denemeyi bıraktı
    await openOnlineKasa();
    act(() => fakeHub.current.giveUp());
    expect(screen.getByRole('status')).toHaveTextContent('Yeniden bağlanıyor');

    // Ne zaman: bekleme süresi geçer
    await act(() => vi.advanceTimersByTimeAsync(RETRY_MS));

    // O zaman: bağlantı yeniden kurulur
    expect(await screen.findByText('Çevrim içi')).toBeInTheDocument();
  });

  it('H5 · Ekrandan çıkınca bağlanma denemesi durur', async () => {
    // Verilen: canlı bağlantı kurulamadı, yeniden deneme bekleniyor
    fakeHub.beforeStart = noConnection;
    const view = openKasa();
    await screen.findByText('Yeniden bağlanıyor');
    const attempt = vi.fn(noConnection);
    fakeHub.beforeStart = attempt;

    // Ne zaman: kasiyer ekrandan çıkar ve bekleme süresi geçer
    view.unmount();
    await vi.advanceTimersByTimeAsync(RETRY_MS);

    // O zaman: yeni deneme yapılmaz
    expect(attempt).not.toHaveBeenCalled();
  });

  it('H5 · Liste gelene kadar "Siparişler yükleniyor" yazar', async () => {
    // Verilen: sunucu yanıtı gecikiyor
    server.use(http.get('/api/orders', () => new Promise<never>(() => {})));

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await screen.findByText('Siparişler yükleniyor…')).toBeInTheDocument();
  });

  it('H5 · Yenisi başlayınca iptal edilen yükleme hata sayılmaz', async () => {
    // Verilen: ilk yükleme sürerken bağlantı henüz kurulmadı
    let connect!: () => void;
    const connected = new Promise<void>((resolve) => (connect = resolve));
    fakeHub.beforeStart = () => connected;
    server.use(http.get('/api/orders', () => new Promise<never>(() => {})));
    openKasa();
    await screen.findByText('Siparişler yükleniyor…');

    // Ne zaman: bağlantı kurulur, ilk yükleme iptal edilip yenisi başlar
    connect();
    await screen.findByText('Çevrim içi');
    await act(() => vi.advanceTimersByTimeAsync(50));

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H5 · Liste yüklenemezse hata gösterilir', async () => {
    // Verilen: sunucu hata döndürüyor
    serverFails();

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Siparişler yüklenemedi.');
  });

  it('H5 · "Tekrar dene" listeyi yeniden yükler', async () => {
    // Verilen: liste yüklenemedi, sonra sunucu düzeldi
    serverFails();
    openKasa();
    await screen.findByText('Çevrim içi');
    const retry = await screen.findByRole('button', { name: 'Tekrar dene' });
    serverReturns([pendingOrder]);

    // Ne zaman
    await userEvent.setup({ advanceTimers: vi.advanceTimersByTime }).click(retry);

    // O zaman: liste gelir, hata yazısı kalkar
    expect(await card('Masa 7')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H5 · Yenileme başarısız olursa eski liste uyarıyla birlikte kalır', async () => {
    // Verilen: liste görünüyor, bağlantı koptu
    await openOnlineKasa();
    act(() => fakeHub.current.drop());
    serverFails();

    // Ne zaman: bağlantı geri gelir ama liste yenilenemez
    act(() => fakeHub.current.comeBack());

    // O zaman: siparişler silinmez, güncel olmayabileceği yazar
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('güncel olmayabilir'));
    expect(tables()).toEqual(['Masa 7']);
  });
});
