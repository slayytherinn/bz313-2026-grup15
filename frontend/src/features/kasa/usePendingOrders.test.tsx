import { act, render, screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type Order } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const masa3: Order = { ...pendingOrder, id: 43, tableNo: 3, createdAt: '2026-12-05T16:45:00Z' };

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

/** Kasa ekranını açar, canlı bağlantı kurulana kadar bekler. */
async function openConnectedKasa(reply: Promise<void> = Promise.resolve()) {
  server.use(
    http.get('/api/orders', async () => {
      await reply;
      return HttpResponse.json([pendingOrder]);
    }),
  );
  const view = openKasa();
  // İstek sayısına bakılmaz: bağlantı hızlı kurulursa ilk istek sunucuya varmadan iptal edilir.
  await waitFor(() => expect(fakeHub.current?.state).toBe('Connected'));
  return view;
}

const card = (name: string) => screen.findByRole('article', { name });
const tables = () => screen.getAllByRole('article').map((c) => c.getAttribute('aria-label'));

function receive(order: Order) {
  act(() => fakeHub.current.emit(HubEvents.ReceiveNewOrder, order));
}

/** Testin elle açtığı kapı: yanıtı ya da bağlantıyı bekletir. */
function gate() {
  let open!: () => void;
  const opened = new Promise<void>((resolve) => (open = resolve));
  return { open, opened };
}

describe('Kasa · canlı siparişler (H5)', () => {
  afterEach(() => sessionStorage.clear());

  it('H5 AC1 · Yeni sipariş sayfa yenilenmeden listeye düşer', async () => {
    // Verilen: kasa ekranı açık, canlı bağlantı kurulu
    await openConnectedKasa();
    await card('Masa 7');

    // Ne zaman: Masa 3 sipariş gönderir
    receive(masa3);

    // O zaman: siparişi listede görünür
    expect(screen.getByRole('article', { name: 'Masa 3' })).toBeInTheDocument();
  });

  it('H5 AC1 · Aynı sipariş iki kez gelirse tek kart görünür', async () => {
    // Verilen: Masa 7'nin siparişi listede
    await openConnectedKasa();
    await card('Masa 7');

    // Ne zaman: aynı sipariş canlı olarak da gelir
    receive(pendingOrder);

    // O zaman: tek kart vardır
    expect(tables()).toEqual(['Masa 7']);
  });

  it('H5 · Canlı gelen sipariş geliş sırasındaki yerine girer', async () => {
    // Verilen: Masa 7'nin siparişi listede
    await openConnectedKasa();
    await card('Masa 7');

    // Ne zaman: ondan önce verilmiş bir sipariş canlı gelir
    receive({ ...masa3, createdAt: '2026-12-05T16:40:00Z' });

    // O zaman: Masa 7'nin üstüne yerleşir
    expect(tables()).toEqual(['Masa 3', 'Masa 7']);
  });

  it('H5 · Liste yüklenirken gelen sipariş kaybolmaz', async () => {
    // Verilen: bağlantı kurulu, listenin yanıtı gecikiyor
    const reply = gate();
    await openConnectedKasa(reply.opened);

    // Ne zaman: Masa 3'ün siparişi, onu içermeyen yanıttan önce gelir
    receive(masa3);
    reply.open();

    // O zaman: ikisi de listededir
    await card('Masa 7');
    expect(tables()).toEqual(['Masa 7', 'Masa 3']);
  });

  it('H5 · Bağlantı kurulurken gelen sipariş kaybolmaz', async () => {
    // Verilen: liste yüklendi, bağlantı henüz kurulmadı
    const connect = gate();
    fakeHub.beforeStart = () => connect.opened;
    openKasa();
    await card('Masa 7');

    // Ne zaman: bu arada Masa 3 sipariş gönderir, sonra bağlantı kurulur
    server.use(http.get('/api/orders', () => HttpResponse.json([masa3, pendingOrder])));
    connect.open();

    // O zaman: olayı kaçırılan sipariş de listeye gelir
    expect(await card('Masa 3')).toBeInTheDocument();
  });

  it('H5 · Canlı bağlantı kurulamazsa liste yine görünür', async () => {
    // Verilen: canlı bağlantı kurulamıyor
    fakeHub.beforeStart = () => Promise.reject(new Error('bağlantı yok'));

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman: bekleyen siparişler yine listelenir
    expect(await card('Masa 7')).toBeInTheDocument();
  });

  it('H5 AC3 · Canlı bağlantı personelin oturumuyla açılır', async () => {
    // Verilen: kasiyer giriş yapmış
    // Ne zaman: kasa ekranını açar
    await openConnectedKasa();

    // O zaman: bağlantı onun token'ını kullanır
    expect(fakeHub.current.getToken()).toBe('mock-token-2');
  });

  it('H5 · Kasa ekranından çıkınca canlı bağlantı kapanır', async () => {
    // Verilen: kasa ekranı açık, canlı bağlantı kurulu
    const view = await openConnectedKasa();
    const connection = fakeHub.current;
    expect(connection.state).toBe('Connected');

    // Ne zaman: kasiyer ekrandan çıkar
    view.unmount();

    // O zaman: bağlantı kapanır
    expect(connection.state).toBe('Disconnected');
  });
});
