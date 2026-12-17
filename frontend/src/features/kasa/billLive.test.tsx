import { act, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, pendingOrder, tableSummaries } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type Bill, type HubEvent } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

/**
 * Adisyon ekranını açar. İlk yükleme bilerek başarısız olur: adisyon ancak bağlantı kurulunca yapılan
 * yüklemeyle görünür, böylece test sürerken yolda kalmış bir yükleme olmaz.
 */
async function openBillPage(bill: Partial<Bill> = {}) {
  let connect!: () => void;
  fakeHub.beforeStart = () => new Promise((resolve) => (connect = resolve));
  serverFails();
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
  render(
    <MemoryRouter initialEntries={['/kasa/adisyon/310']}>
      <AppRoutes />
    </MemoryRouter>,
  );
  await screen.findByRole('alert');
  serverReturns(bill);
  connect();
  await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ });
}

function serverReturns(changes: Partial<Bill>) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));
}

function serverFails() {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({}, { status: 500 })));
}

const emit = (event: HubEvent, payload: unknown) => act(() => fakeHub.current.emit(event, payload));
const paidInFull: Partial<Bill> = { status: 'Closed', paid: 215, remaining: 0 };
const cardPayment = {
  billId: 310, tableNo: 7, paymentId: 7002, method: 'Card', amount: 115, remaining: 0, billStatus: 'Closed',
};

describe('Kasa · adisyonun canlı güncellenmesi (H4)', () => {
  afterEach(() => sessionStorage.clear());

  it('H4 · Başka kasada ödeme kaydedilince adisyon yenilenir', async () => {
    // Verilen: ekranda 115 TL kalan görünüyor
    await openBillPage();
    serverReturns(paidInFull);

    // Ne zaman: başka bir kasa kalan 115 TL'yi kartla alır
    emit(HubEvents.PaymentRecorded, cardPayment);

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H4 · Başka kasada iptal edilen ödeme, nedeniyle birlikte listede kalır', async () => {
    // Verilen: ekranda 100 TL'lik ödeme görünüyor; iptal edilen ödeme silinmez (Bölüm 4, madde 36)
    await openBillPage();
    const manager = { id: 1, fullName: 'Yönetici' };
    const cancelled = {
      ...openBill.payments[0], cancelledAt: '2026-12-05T17:20:00Z', cancelledBy: manager,
      cancelApprovedBy: manager, cancelReason: 'Yanlış masaya girildi.',
    };
    serverReturns({ payments: [cancelled], paid: 0, remaining: 215 });

    // Ne zaman: başka bir kasa bu ödemeyi iptal eder
    emit(HubEvents.PaymentCancelled, { billId: 310, tableNo: 7, paymentId: 7001, remaining: 215, billStatus: 'Open' });

    // O zaman
    expect(await screen.findByText('İptal edildi: Yanlış masaya girildi.')).toBeInTheDocument();
  });

  it('H4 · Başka adisyonun ödemesi bu ekranı yenilemez', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    await openBillPage();
    serverReturns(paidInFull);

    // Ne zaman: başka bir adisyona ödeme yapılır
    emit(HubEvents.PaymentRecorded, { ...cardPayment, billId: 311 });
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    // O zaman
    expect(screen.getByText('Açık')).toBeInTheDocument();
  });

  it.each([
    ['bu adisyonun masası değişince', 310],
    ['bir masa boşalınca', null],
  ])('H17 · Başka kasada aktarma yapılıp %s adisyon yenilenir', async (_name, openBillId) => {
    // Verilen: Masa 7'nin adisyonu açık
    await openBillPage();
    serverReturns(paidInFull);

    // Ne zaman
    emit(HubEvents.TableStatusChanged, { ...tableSummaries[1], openBillId });

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H17 · Başka adisyonun masası değişince bu ekran yenilenmez', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    await openBillPage();
    serverReturns(paidInFull);

    // Ne zaman: 311 numaralı adisyonun masası değişir
    emit(HubEvents.TableStatusChanged, { ...tableSummaries[1], openBillId: 311 });
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    // O zaman
    expect(screen.getByText('Açık')).toBeInTheDocument();
  });

  it('H4 · Masadan yeni sipariş gelince onay bekleyen sipariş uyarısı çıkar', async () => {
    // Verilen: adisyonda onay bekleyen sipariş yok
    await openBillPage();
    serverReturns({ pendingOrders: [pendingOrder] });

    // Ne zaman: Masa 7 yeni sipariş gönderir
    emit(HubEvents.ReceiveNewOrder, pendingOrder);

    // O zaman
    expect(await screen.findByText(/Onay bekleyen 1 sipariş/)).toBeInTheDocument();
  });

  it('H4 · Sipariş onaylanınca ürünleri adisyonda görünür', async () => {
    // Verilen: siparişi henüz onaylanmamış, boş adisyon
    await openBillPage({ items: [], payments: [], total: 0, paid: 0, remaining: 0 });
    serverReturns({});

    // Ne zaman: başka bir kasa siparişi onaylar
    emit(HubEvents.OrderStatusChanged, { orderId: 42, tableNo: 7, status: 'Approved', printStatus: 'Pending' });

    // O zaman
    expect(await screen.findByText('Mercimek Çorbası')).toBeInTheDocument();
  });

  it('H4 · Bağlantı kopunca "Yeniden bağlanıyor" görünür', async () => {
    // Verilen: ekran çevrim içi
    await openBillPage();

    // Ne zaman: bağlantı kopar
    act(() => fakeHub.current.drop());

    // O zaman
    expect(screen.getByRole('status')).toHaveTextContent('Yeniden bağlanıyor');
  });

  it('H4 · Bağlantı yokken yapılan ödeme, bağlantı dönünce görünür', async () => {
    // Verilen: bağlantı kopukken kalan tutar ödendi
    await openBillPage();
    act(() => fakeHub.current.drop());
    serverReturns(paidInFull);

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H4 · Yenileme başarısız olursa adisyonun eski olabileceği yazar', async () => {
    // Verilen: adisyon ekranda, sunucu artık hata veriyor
    await openBillPage();
    serverFails();

    // Ne zaman: adisyonun yenilenmesi gerekir
    emit(HubEvents.PaymentRecorded, cardPayment);

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Adisyon yenilenemedi; güncel olmayabilir.');
  });
});
