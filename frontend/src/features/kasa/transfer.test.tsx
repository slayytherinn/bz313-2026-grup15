import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, pendingOrder, staff, tableSummaries } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { Bill } from '../../shared/contract';
import { saveSession } from '../auth/session';

/** Masa 7'nin ödemesi alınmamış adisyonu: 2 Mercimek ve 1 Ayran, 215 TL. */
const unpaidBill: Bill = { ...openBill, payments: [], paid: 0, remaining: 215 };
const movedBill: Bill = { ...unpaidBill, id: 311, tableNo: 3 };
const closedBill: Bill = { ...unpaidBill, status: 'Closed', items: [], total: 0, remaining: 0 };

async function openBillPage(username = 'kasa1') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={['/kasa/adisyon/310']}>
      <AppRoutes />
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ });
}

function billReturns(bill: Bill) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json(bill)));
}

/** Aktarma isteklerini yanıtlar, gelen gövdeleri toplar. */
function transfersReturn(reply: () => Response | Promise<Response>) {
  const sent: unknown[] = [];
  server.use(
    http.post('/api/bills/310/transfer', async ({ request }) => {
      sent.push(await request.json());
      return reply();
    }),
  );
  return sent;
}

/** Aktarma başarılı olur: sunucudaki kaynak adisyon da aynı anda değişir. */
const moves = (sourceBill: Bill) => () => {
  billReturns(sourceBill);
  return HttpResponse.json({ sourceBill, targetBill: movedBill });
};

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });
const panel = () => within(screen.getByRole('region', { name: 'Masa aktarma' }));
const click = (name: string) => userEvent.click(screen.getByRole('button', { name }));
const alert = () => screen.findByRole('alert');

/** Formu açar ve hedef olarak Masa 3'ü seçer. */
async function chooseTable3() {
  await click('Başka masaya aktar');
  await screen.findByRole('option', { name: 'Masa 3 · Boş' });
  await userEvent.selectOptions(screen.getByLabelText('Hedef masa'), 'Masa 3 · Boş');
}

async function chooseItems() {
  await userEvent.click(screen.getByLabelText('Seçilen ürünler'));
  await userEvent.click(panel().getByRole('button', { name: 'Mercimek Çorbası artır' }));
}

describe('Kasa · masa aktarma (H17)', () => {
  beforeEach(() => billReturns(unpaidBill));
  afterEach(() => sessionStorage.clear());

  it('B4-M20 · Bütün ürünler aktarılabilir', async () => {
    // Verilen: hedef olarak Masa 3 seçili
    const sent = transfersReturn(moves(closedBill));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer bütün ürünleri aktarır
    await click('Aktar');

    // O zaman
    await waitFor(() => expect(sent).toEqual([{ targetTableId: 3, allItems: true }]));
  });

  it('B4-M22 · Satırın bir kısmı aktarılabilir', async () => {
    // Verilen: hedef olarak Masa 3 seçili, adisyonda 2 Mercimek var
    const sent = transfersReturn(moves(unpaidBill));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer bir Mercimek aktarır
    await chooseItems();
    await click('Aktar');

    // O zaman
    const { id } = pendingOrder.items[0];
    await waitFor(() => expect(sent).toEqual([{ targetTableId: 3, items: [{ orderItemId: id, quantity: 1 }] }]));
  });

  it('H17 · Aktarmadan sonra hedef masa yazar', async () => {
    // Verilen: hedef olarak Masa 3 seçili
    transfersReturn(moves(unpaidBill));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer aktarır
    await click('Aktar');

    // O zaman
    expect(await screen.findByText(/Ürünler Masa 3 adisyonuna aktarıldı/)).toBeInTheDocument();
  });

  it('H17 · Aktarmadan sonra hedef adisyon açılabilir', async () => {
    // Verilen: ürünler Masa 3'e aktarıldı
    transfersReturn(moves(unpaidBill));
    server.use(http.get('/api/bills/311', () => HttpResponse.json(movedBill)));
    await openBillPage();
    await chooseTable3();
    await click('Aktar');

    // Ne zaman: kasiyer hedef adisyonu açar
    await userEvent.click(await screen.findByRole('link', { name: 'Masa 3 adisyonunu aç' }));

    // O zaman
    expect(await screen.findByRole('heading', { name: /Masa 3 · Adisyon/ })).toBeInTheDocument();
  });

  it('B4-M24 · Bütün ürünler aktarılınca kaynak adisyon kapanmış görünür', async () => {
    // Verilen: hedef olarak Masa 3 seçili
    transfersReturn(moves(closedBill));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer bütün ürünleri aktarır
    await click('Aktar');

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('B4-M24 · Kaynak adisyon kapansa da aktarma bilgisi ekranda kalır', async () => {
    // Verilen: hedef olarak Masa 3 seçili
    transfersReturn(moves(closedBill));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer bütün ürünleri aktarır
    await click('Aktar');
    await screen.findByText('Kapandı');

    // O zaman
    expect(screen.getByText(/Ürünler Masa 3 adisyonuna aktarıldı/)).toBeInTheDocument();
  });

  it('B4-M23 · Adisyonun kendi masası hedef olarak seçilemez', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    await openBillPage();

    // Ne zaman: kasiyer hedef masaları açar
    await chooseTable3();

    // O zaman
    expect(screen.queryByRole('option', { name: /Masa 7/ })).not.toBeInTheDocument();
  });

  it('B4-M23 · Pasif masa hedef olarak seçilemez', async () => {
    // Verilen: yöneticinin listesinde pasif Masa 5 de var
    server.use(http.get('/api/tables', () =>
      HttpResponse.json([tableSummaries[0], { ...tableSummaries[0], id: 5, no: 5, isActive: false }])));
    await openBillPage('yonetici');

    // Ne zaman: yönetici hedef masaları açar
    await chooseTable3();

    // O zaman
    expect(screen.queryByRole('option', { name: /Masa 5/ })).not.toBeInTheDocument();
  });

  it('H17 · Hedef masa seçilmeden aktarılamaz', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    await openBillPage();

    // Ne zaman: kasiyer formu açar, masa seçmez
    await click('Başka masaya aktar');

    // O zaman
    expect(screen.getByRole('button', { name: 'Aktar' })).toBeDisabled();
  });

  it('H17 · Ürün seçilmeden "Seçilen ürünler" aktarılamaz', async () => {
    // Verilen: hedef olarak Masa 3 seçili
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer "Seçilen ürünler"i işaretler, ürün seçmez
    await userEvent.click(screen.getByLabelText('Seçilen ürünler'));

    // O zaman
    expect(screen.getByRole('button', { name: 'Aktar' })).toBeDisabled();
  });

  it.each([
    ['B4-M21', 'ödeme alınmış', openBill, 'Ödeme alınmış adisyon aktarılamaz'],
    ['B4-M20', 'onay bekleyen siparişi olan', { ...unpaidBill, pendingOrders: [pendingOrder] }, 'Onay bekleyen sipariş varken'],
  ])('%s · Adisyon %s ise nedeni yazar', async (_rule, _name, bill, reason) => {
    // Verilen
    billReturns(bill);

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(panel().getByText(new RegExp(reason))).toBeInTheDocument();
  });

  it('B4-M21 · Ödeme alınmış adisyonda aktarma düğmesi yoktur', async () => {
    // Verilen: 100 TL ödenmiş
    billReturns(openBill);

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.queryByRole('button', { name: 'Başka masaya aktar' })).not.toBeInTheDocument();
  });

  it('B4-M21 · İptal edilmiş ödeme aktarmaya engel değildir', async () => {
    // Verilen: tek ödeme iptal edilmiş
    const payment = { ...openBill.payments[0], cancelledAt: '2026-12-05T17:20:00Z', cancelReason: 'Yanlış masa' };
    billReturns({ ...unpaidBill, payments: [payment] });

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.getByRole('button', { name: 'Başka masaya aktar' })).toBeInTheDocument();
  });

  it.each([
    ['garson', 'garson1', unpaidBill],
    ['ürünü olan kapanmış adisyonda kasiyer', 'kasa1', { ...unpaidBill, status: 'Closed' as const }],
    ['ürünsüz adisyonda kasiyer', 'kasa1', { ...unpaidBill, items: [] }],
  ])('B4-M27 · Aktarma bölümünü %s görmez', async (_name, username, bill) => {
    // Verilen
    billReturns(bill);

    // Ne zaman: adisyonu açar
    await openBillPage(username);

    // O zaman
    expect(screen.queryByRole('region', { name: 'Masa aktarma' })).not.toBeInTheDocument();
  });

  it.each([
    [409, 'BILL_HAS_PAYMENTS', 'Ödeme alınmış adisyon aktarılamaz'],
    [409, 'BILL_HAS_PENDING_ORDERS', 'Onay bekleyen sipariş varken'],
    [409, 'BILL_CLOSED', 'Adisyon kapanmış'],
    [409, 'ORDER_ITEM_NOT_TRANSFERABLE', 'ürünler bu arada değişti'],
    [409, 'TABLE_INACTIVE', 'Hedef masa pasif'],
    [403, 'FORBIDDEN_ROLE', 'Aktarma yetkiniz yok.'],
    [500, undefined, 'Aktarma doğrulanamadı.'],
  ])('H17 · Aktarma kabul edilmezse nedeni yazar (%s %s)', async (status, code, message) => {
    // Verilen: sunucu aktarmayı kabul etmiyor
    transfersReturn(() => problem(status, code));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer aktarır
    await click('Aktar');

    // O zaman
    expect(await alert()).toHaveTextContent(message);
  });

  it('H17 · Sunucuya ulaşılamazsa adisyona bakılması istenir', async () => {
    // Verilen: bağlantı yok
    transfersReturn(() => HttpResponse.error());
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer aktarır
    await click('Aktar');

    // O zaman
    expect(await alert()).toHaveTextContent('Ürünler hâlâ bu adisyondaysa tekrar deneyin.');
  });

  it('H17 · Yanıtı kaybolan aktarma gerçekleştiyse adisyon yenilenir', async () => {
    // Verilen: aktarma yapıldı ama yanıtı ulaşmadı
    transfersReturn(() => {
      billReturns(closedBill);
      return HttpResponse.error();
    });
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer aktarır
    await click('Aktar');

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H17 · Başarısız denemeden sonra seçim sıfırlanır', async () => {
    // Verilen: bağlantı yok, bir Mercimek seçili
    transfersReturn(() => HttpResponse.error());
    await openBillPage();
    await chooseTable3();
    await chooseItems();

    // Ne zaman: kasiyer aktarmayı dener
    await click('Aktar');
    await alert();

    // O zaman
    expect(screen.getByRole('button', { name: 'Aktar' })).toBeDisabled();
  });

  it('H17 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    const sent = transfersReturn(() => new Promise(() => {}));
    await openBillPage();
    await chooseTable3();

    // Ne zaman: kasiyer aktarır
    await click('Aktar');
    await waitFor(() => expect(sent).toHaveLength(1));

    // O zaman
    expect(screen.getByRole('button', { name: 'Aktar' })).toBeDisabled();
  });

  it('H17 · Masalar yüklenemezse tekrar denenebilir', async () => {
    // Verilen: masa listesi alınamadı
    server.use(http.get('/api/tables', () => problem(500), { once: true }));
    await openBillPage();
    await click('Başka masaya aktar');

    // Ne zaman: kasiyer tekrar dener
    await userEvent.click(await panel().findByRole('button', { name: 'Tekrar dene' }));

    // O zaman
    expect(await screen.findByRole('option', { name: 'Masa 3 · Boş' })).toBeInTheDocument();
  });
});
