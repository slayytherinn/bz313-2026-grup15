import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, pendingOrder, staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { Bill, Order } from '../../shared/contract';
import { saveSession } from '../auth/session';

const approvedOrder: Order = { ...pendingOrder, status: 'Approved' };
const cancelledOrder: Order = { ...pendingOrder, status: 'Cancelled' };

/** Masa 7'nin adisyonunu açar: 42 numaralı sipariş, 2 Mercimek (90 TL) + 1 Ayran (35 TL), 100 TL ödenmiş. */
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

const button = (name: string) => screen.getByRole('button', { name });
const click = (name: string) => userEvent.click(button(name));

function billReturns(changes: Partial<Bill>) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));
}

/** Düzeltme ve iptal isteklerini yanıtlar, gelenleri toplar. Adisyon ancak istek gelince `after` hâlini alır. */
function changesReturn(reply: () => Response, after?: Partial<Bill>) {
  const sent: unknown[] = [];
  const handle = async ({ request }: { request: Request }) => {
    sent.push({ url: new URL(request.url).pathname, body: await request.json() });
    if (after) billReturns(after);
    return reply();
  };
  server.use(http.put('/api/orders/:id/items', handle), http.post('/api/orders/:id/cancel', handle));
  return sent;
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });

async function removeAyran() {
  await click('Düzelt');
  await click('Ayran azalt');
  await userEvent.type(screen.getByRole('textbox', { name: 'Düzeltme nedeni' }), 'Müşteri ayranı istemedi.');
  await click('Düzeltmeyi kaydet');
}

async function cancel() {
  await click('İptal et');
  await userEvent.type(screen.getByRole('textbox', { name: 'İptal nedeni' }), 'Müşteri vazgeçti.');
  await click('Siparişi iptal et');
}

const fromTable4 = openBill.items.map((item) => ({ ...item, transferredFromTableNo: 4 }));

describe('Kasa · onaylanmış siparişi düzeltme ve iptal (H10)', () => {
  afterEach(() => sessionStorage.clear());

  it('H10 · Onaylanmış siparişten çıkarılan ürün nedeniyle gönderilir', async () => {
    // Verilen: adisyonda 1 Ayran var
    const sent = changesReturn(() => HttpResponse.json(approvedOrder));
    await openBillPage();

    // Ne zaman: kasiyer Ayranı çıkarır
    await removeAyran();

    // O zaman
    await waitFor(() => expect(sent).toEqual([{
      url: '/api/orders/42/items',
      body: { items: [{ orderItemId: 5002, quantity: 0 }], reason: 'Müşteri ayranı istemedi.' },
    }]));
  });

  it('H10 · Düzeltmeden sonra adisyonun yeni tutarları görünür', async () => {
    // Verilen: kalan 115 TL
    changesReturn(() => HttpResponse.json(approvedOrder), { items: [openBill.items[0]], total: 180, remaining: 80 });
    await openBillPage();

    // Ne zaman: kasiyer Ayranı çıkarır
    await removeAyran();

    // O zaman
    expect(await screen.findByText('80,00 TL')).toBeInTheDocument();
  });

  it('H10 · Sipariş nedeniyle iptal edilir', async () => {
    // Verilen: adisyonda 42 numaralı sipariş var
    const sent = changesReturn(() => HttpResponse.json(cancelledOrder));
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal eder
    await cancel();

    // O zaman
    await waitFor(() =>
      expect(sent).toEqual([{ url: '/api/orders/42/cancel', body: { reason: 'Müşteri vazgeçti.' } }]));
  });

  it('H10 · Tek siparişi iptal edilen adisyon kapanmış görünür', async () => {
    // Verilen: ödeme alınmamış; satırı kalmayan adisyonu sunucu kapatır (Bölüm 4, madde 33)
    billReturns({ payments: [], paid: 0, remaining: 215 });
    const closed: Partial<Bill> = { items: [], payments: [], total: 0, paid: 0, remaining: 0, status: 'Closed' };
    changesReturn(() => HttpResponse.json(cancelledOrder), closed);
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H10 · Başka masaya aktarılmış ürün kaldıysa iptalden sonra bildirilir', async () => {
    // Verilen: siparişin bir ürünü başka masada; sunucu onu iptal etmez, sipariş onaylı kalır (madde 35)
    changesReturn(() => HttpResponse.json(approvedOrder));
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('başka masaya aktarılmış ürünler o masada kaldı');
  });

  it('H10 · Düzeltmeden sonra aktarılmış ürün uyarısı çıkmaz', async () => {
    // Verilen: düzeltilen sipariş onaylı kalır
    changesReturn(() => HttpResponse.json(approvedOrder));
    await openBillPage();

    // Ne zaman: kasiyer Ayranı çıkarır
    await removeAyran();

    // O zaman: form kapanır, uyarı yoktur
    await screen.findByRole('button', { name: 'Düzelt' });
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H10 · Aktarılan satırın siparişi bu masadan iptal edilemez', async () => {
    // Verilen: ürünler Masa 4'ün siparişinden aktarılmış
    billReturns({ items: fromTable4 });

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.queryByRole('button', { name: 'İptal et' })).not.toBeInTheDocument();
  });

  it('H10 · Aktarılan satırların hepsi 0 yapılırsa kararı sunucu verir', async () => {
    // Verilen: siparişin diğer ürünleri başka masada olabilir
    billReturns({ items: [fromTable4[1]] });
    await openBillPage();

    // Ne zaman: kasiyer aktarılan Ayranı 0 yapar
    await click('Düzelt');
    await click('Ayran azalt');

    // O zaman
    expect(button('Düzeltmeyi kaydet')).toBeEnabled();
  });

  it('H10 · Onaylanmış siparişin bütün ürünleri çıkarılamaz, iptal önerilir', async () => {
    // Verilen: siparişte yalnızca 1 Ayran kalmış
    billReturns({ items: [openBill.items[1]] });
    await openBillPage();

    // Ne zaman: kasiyer Ayranı 0 yapar
    await click('Düzelt');
    await click('Ayran azalt');

    // O zaman
    expect(screen.getByText('Bütün ürünler çıkarılamaz; bunun için siparişi iptal edin.')).toBeInTheDocument();
  });

  it('H10 · Her sipariş yalnızca kendi ürünleriyle düzeltilir', async () => {
    // Verilen: Ayran ayrı bir siparişte
    billReturns({ items: [openBill.items[0], { ...openBill.items[1], orderId: 43 }] });
    await openBillPage();

    // Ne zaman: kasiyer ikinci siparişi düzeltmeye başlar
    const second = within(screen.getByRole('group', { name: '#0043' }));
    await userEvent.click(second.getByRole('button', { name: 'Düzelt' }));

    // O zaman
    expect(screen.queryByRole('button', { name: 'Mercimek Çorbası azalt' })).not.toBeInTheDocument();
  });

  it('H10 · Her siparişin ürünleri adediyle yazar', async () => {
    // Verilen: 42 numaralı siparişte 2 Mercimek, 1 Ayran var
    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.getByRole('group', { name: '#0042' })).toHaveTextContent('2 × Mercimek Çorbası, 1 × Ayran');
  });

  it.each([
    ['düzeltmede', removeAyran],
    ['iptalde', cancel],
  ])('Madde 34 · Toplam ödenenin altına düşecekse %s nedeni yazar', async (_name, change) => {
    // Verilen: 100 TL ödenmiş; sunucu değişikliği kabul etmiyor
    changesReturn(() => problem(409, 'TOTAL_BELOW_PAID'));
    await openBillPage();

    // Ne zaman: kasiyer siparişi değiştirir
    await change();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Önce ödeme iptal edilmeli.');
  });

  it.each([
    ['Sipariş artık değiştirilemiyorsa (409)', () => problem(409, 'ORDER_NOT_EDITABLE'), 'Sipariş artık değiştirilemiyor'],
    ['Hesabın yetkisi yoksa (403)', () => problem(403, 'FORBIDDEN_ROLE'), 'Siparişi değiştirme yetkiniz yok.'],
    ['Sunucuya ulaşılamazsa', () => HttpResponse.error(), 'Sunucuya ulaşılamadı.'],
  ])('H10 · %s iptalde nedeni yazar', async (_name, reply, message) => {
    // Verilen: sunucu iptali kaydetmiyor
    changesReturn(reply);
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it('H10 · Değişiklik kabul edilmezse adisyon yenilenir', async () => {
    // Verilen: başka kasa Ayranı çıkardı, bu ekran hâlâ kalanı 115 TL gösteriyor
    changesReturn(() => problem(409, 'ORDER_NOT_EDITABLE'), { items: [openBill.items[0]], total: 180, remaining: 80 });
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal etmeyi dener
    await cancel();

    // O zaman
    expect(await screen.findByText('80,00 TL')).toBeInTheDocument();
  });

  it('H10 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    server.use(http.post('/api/orders/:id/cancel', () => new Promise(() => {})));
    await openBillPage();

    // Ne zaman: kasiyer siparişi iptal eder
    await cancel();

    // O zaman
    expect(button('Siparişi iptal et')).toBeDisabled();
  });

  it('H10 · Kapanmış adisyonda sipariş düzeltilemez', async () => {
    // Verilen: adisyon kapanmış
    billReturns({ status: 'Closed', paid: 215, remaining: 0 });

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.queryByRole('button', { name: 'Düzelt' })).not.toBeInTheDocument();
  });

  it('Bölüm 6 · Yönetici siparişi düzeltebilir', async () => {
    // Verilen: adisyon açık
    // Ne zaman: yönetici adisyonu açar
    await openBillPage('yonetici');

    // O zaman
    expect(button('Düzelt')).toBeInTheDocument();
  });

  it('Bölüm 6 · Garson sipariş düzeltme alanını görmez', async () => {
    // Verilen: adisyon açık
    // Ne zaman: garson adisyonu açar
    await openBillPage('garson1');

    // O zaman
    expect(screen.queryByRole('region', { name: 'Siparişleri düzelt' })).not.toBeInTheDocument();
  });
});
