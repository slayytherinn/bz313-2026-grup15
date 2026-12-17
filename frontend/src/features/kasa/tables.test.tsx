import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder, staff, tableSummaries } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type HubEvent, type Table } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const [masa3, masa7] = tableSummaries;

function openKasa(username = 'kasa1') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={['/kasa']}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

function serverReturns(list: Table[]) {
  server.use(http.get('/api/tables', () => HttpResponse.json(list)));
}

function serverFails() {
  server.use(http.get('/api/tables', () => HttpResponse.json({}, { status: 500 })));
}

/**
 * İlk yükleme bilerek başarısız olur: masalar ancak bağlantı kurulunca yapılan yüklemeyle görünür,
 * böylece test sürerken yolda kalmış bir yükleme olmaz.
 */
async function openConnectedKasa() {
  let connect!: () => void;
  fakeHub.beforeStart = () => new Promise((resolve) => (connect = resolve));
  serverFails();
  openKasa();
  await (await panel()).findByRole('alert');
  serverReturns([masa3]);
  connect();
  await (await panel()).findByText('Masa 3');
}

const panel = async () => within(await screen.findByRole('region', { name: 'Masalar' }));
const tile = async (name: string) => (await (await panel()).findByText(name)).closest('li')!;
const emit = (event: HubEvent, payload: unknown) => act(() => fakeHub.current.emit(event, payload));

describe('Kasa · masalar paneli (H4, H5)', () => {
  afterEach(() => sessionStorage.clear());

  it.each([
    ['boş', masa3, 'Boş'],
    ['dolu', { ...masa3, status: 'Occupied', openBillId: 311 } as Table, 'Dolu'],
    ['onay bekleyen', { ...masa3, status: 'HasPendingOrder', openBillId: 311 } as Table, 'Onay bekleyen sipariş var'],
  ])('H4 · Masanın durumu yazar: %s', async (_name, table, label) => {
    // Verilen: Masa 3 bu durumda
    serverReturns([table]);

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await tile('Masa 3')).toHaveTextContent(label);
  });

  it('B5.4 · Yönetici pasif masayı "Pasif" olarak görür', async () => {
    // Verilen: Masa 3 pasif
    serverReturns([{ ...masa3, isActive: false }]);

    // Ne zaman: yönetici kasa ekranını açar
    openKasa('yonetici');

    // O zaman
    expect(await tile('Masa 3')).toHaveTextContent('Pasif');
  });

  it('H4 · Açık adisyonu olan masada kalan tutar yazar', async () => {
    // Verilen: Masa 7'nin kalanı 115 TL
    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await tile('Masa 7')).toHaveTextContent('Kalan 115,00 TL');
  });

  it('H4 · Boş masada kalan tutar yazmaz', async () => {
    // Verilen: Masa 3 boş
    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await tile('Masa 3')).not.toHaveTextContent('Kalan');
  });

  it('H4 · Masaya basınca açık adisyonu açılır', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    openKasa();
    await tile('Masa 7');

    // Ne zaman: kasiyer Masa 7'ye basar
    await userEvent.click((await panel()).getByRole('link', { name: /Masa 7/ }));

    // O zaman
    expect(await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ })).toBeInTheDocument();
  });

  it('H4 · Boş masa bağlantı değildir', async () => {
    // Verilen: Masa 3 boş
    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(within(await tile('Masa 3')).queryByRole('link')).not.toBeInTheDocument();
  });

  it('Bölüm 5.5 · Garson çağıran masa işaretlenir', async () => {
    // Verilen: Masa 3 garson çağırmış
    serverReturns([{ ...masa3, hasOpenWaiterCall: true }]);

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await tile('Masa 3')).toHaveTextContent('Garson çağırıyor');
  });

  it('Bölüm 5.5 · Garson çağırmayan masa işaretlenmez', async () => {
    // Verilen: Masa 3 garson çağırmamış
    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await tile('Masa 3')).not.toHaveTextContent('Garson çağırıyor');
  });

  it('Bölüm 6 · Garson masaları görür', async () => {
    // Verilen: garson giriş yapmış
    // Ne zaman: kasa ekranını açar
    openKasa('garson1');

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });

  it('H4 · Masa yoksa bunu bildiren not yazar', async () => {
    // Verilen: hiç masa tanımlanmamış
    serverReturns([]);

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await (await panel()).findByText('Masa yok.')).toBeInTheDocument();
  });

  it('H4 · Masalar yüklenemezse siparişler yine görünür', async () => {
    // Verilen: masa listesi alınamıyor
    serverFails();

    // Ne zaman: kasiyer kasa ekranını açar
    openKasa();

    // O zaman
    expect(await screen.findByRole('article', { name: 'Masa 7' })).toBeInTheDocument();
  });

  it('H4 · Yüklenemeyen masalar tekrar denenebilir', async () => {
    // Verilen: masalar yüklenemedi
    serverFails();
    openKasa();
    expect(await (await panel()).findByRole('alert')).toHaveTextContent('Masalar yüklenemedi.');
    serverReturns([masa7]);

    // Ne zaman: kasiyer tekrar dener
    await userEvent.click((await panel()).getByRole('button', { name: 'Tekrar dene' }));

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });

  it.each([
    [HubEvents.ReceiveNewOrder, pendingOrder],
    [HubEvents.OrderStatusChanged, { orderId: 42, tableNo: 7, status: 'Approved', printStatus: 'Pending' }],
    [HubEvents.PaymentRecorded, { billId: 310, tableNo: 7, paymentId: 7002, remaining: 0 }],
    [HubEvents.PaymentCancelled, { billId: 310, tableNo: 7, paymentId: 7001, remaining: 215 }],
    [HubEvents.TableStatusChanged, masa7],
    [HubEvents.WaiterCalled, { callId: 1, tableNo: 7, createdAt: '2026-12-05T16:42:00Z' }],
  ])('H5 · %s olayı gelince masalar yenilenir', async (event, payload) => {
    // Verilen: ekranda yalnızca Masa 3 var
    await openConnectedKasa();
    serverReturns([masa3, masa7]);

    // Ne zaman
    emit(event, payload);

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });

  it('H5 AC2 · Bağlantı dönünce masalar yenilenir', async () => {
    // Verilen: bağlantı kopukken Masa 7 doldu
    await openConnectedKasa();
    act(() => fakeHub.current.drop());
    serverReturns([masa3, masa7]);

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });

  it('H4 · Yenileme başarısız olursa masaların eski olabileceği yazar', async () => {
    // Verilen: Masa 3 ekranda, sunucu artık hata veriyor
    await openConnectedKasa();
    serverFails();

    // Ne zaman: masaların yenilenmesi gerekir
    emit(HubEvents.TableStatusChanged, masa7);

    // O zaman
    expect(await (await panel()).findByRole('alert')).toHaveTextContent('Masalar yenilenemedi; güncel olmayabilir.');
  });

  it('H3 · Sipariş onaylanınca olay gelmese de masalar yenilenir', async () => {
    // Verilen: Masa 7'nin siparişi onay bekliyor, masalarda yalnızca Masa 3 var
    await openConnectedKasa();
    await screen.findByRole('article', { name: 'Masa 7' });
    serverReturns([masa3, masa7]);

    // Ne zaman: kasiyer siparişi onaylar
    await userEvent.click(screen.getByRole('button', { name: 'Onayla' }));

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });

  it('H10 · Sipariş düzeltilince olay gelmese de masalar yenilenir', async () => {
    // Verilen: Masa 7'nin siparişi onay bekliyor, masalarda yalnızca Masa 3 var
    await openConnectedKasa();
    const card = within(await screen.findByRole('article', { name: 'Masa 7' }));
    server.use(http.put('/api/orders/42/items', () => HttpResponse.json(pendingOrder)));
    serverReturns([masa3, masa7]);

    // Ne zaman: kasiyer Ayran'ı bir artırıp kaydeder
    await userEvent.click(card.getByRole('button', { name: 'Düzelt' }));
    await userEvent.click(card.getByRole('button', { name: 'Ayran artır' }));
    await userEvent.type(card.getByLabelText('Düzeltme nedeni'), 'Müşteri istedi.');
    await userEvent.click(card.getByRole('button', { name: 'Düzeltmeyi kaydet' }));

    // O zaman
    expect(await tile('Masa 7')).toBeInTheDocument();
  });
});
