import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill } from '../../mocks/data';
import { createBillHandlers } from '../../mocks/handlers/bills';
import { server } from '../../mocks/server';
import { HubEvents, type Bill, type PaymentItem } from '../../shared/contract';
import { changeLanguage } from '../../shared/i18n/setup';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

/** Masa 7'nin adisyonunu açıp "Ürün seçerek"e geçer: 2 Mercimek (90 TL) + 1 Ayran (35 TL), kalan 115 TL. */
async function openItemPayment() {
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
  await userEvent.click(await screen.findByLabelText('Ürün seçerek'));
}

const button = (name: string) => screen.getByRole('button', { name });
const click = (name: string) => userEvent.click(button(name));
const picker = () => within(screen.getByRole('group', { name: 'Ödenecek ürünler' }));

/** Seçimin tutarı gelince ödemeyi kaydeder. */
async function pay() {
  await waitFor(() => expect(button('Ödemeyi kaydet')).toBeEnabled());
  await click('Ödemeyi kaydet');
}

function billReturns(changes: Partial<Bill>) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));
}

function quoteReturns(reply: (items: PaymentItem[]) => Response | Promise<Response>) {
  server.use(
    http.post('/api/bills/310/payment-quote', async ({ request }) =>
      reply(((await request.json()) as { items: PaymentItem[] }).items)),
  );
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });
const oneSoupPaid = [{ ...openBill.items[0], paidQuantity: 1 }, openBill.items[1]];

describe('Kasa · ürün seçerek ödeme (H4)', () => {
  beforeEach(() => server.use(...createBillHandlers()));
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H4 · Seçilen ürünlerin tutarı sunucudan gelir', async () => {
    // Verilen: sunucu bu seçim için 90 TL dönüyor
    await openItemPayment();

    // Ne zaman: kasiyer 1 Mercimek seçer
    await click('Mercimek Çorbası artır');

    // O zaman
    expect(await picker().findByText('90,00 TL')).toBeInTheDocument();
  });

  it('H4 · Seçilen ürünler ödenince kalan tutar azalır', async () => {
    // Verilen: kalan 115 TL, 1 Mercimek seçili
    await openItemPayment();
    await click('Mercimek Çorbası artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    expect(await screen.findByText('25,00 TL')).toBeInTheDocument();
  });

  it('H4 · Ödenen adet adisyondaki satırda yazar', async () => {
    // Verilen: 2 Mercimek'ten biri seçili
    await openItemPayment();
    await click('Mercimek Çorbası artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    expect(await screen.findByText('1 adedi ödendi')).toBeInTheDocument();
  });

  it('H4 · Tamamı ödenen ürün yeniden seçilemez', async () => {
    // Verilen: tek Ayran seçili
    await openItemPayment();
    await click('Ayran artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    await waitFor(() => expect(picker().queryByText('Ayran')).not.toBeInTheDocument());
  });

  it('H4 · Ödemeden sonra seçim sıfırlanır', async () => {
    // Verilen: 1 Mercimek seçili
    await openItemPayment();
    await click('Mercimek Çorbası artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    const soup = within(picker().getByRole('listitem', { name: 'Mercimek Çorbası' }));
    expect(await soup.findByText('0 / 1')).toBeInTheDocument();
  });

  it('H4 · Ödenmemiş adetten fazlası seçilemez', async () => {
    // Verilen: adisyonda 1 Ayran var
    await openItemPayment();

    // Ne zaman: kasiyer 1 Ayran seçer
    await click('Ayran artır');

    // O zaman
    expect(button('Ayran artır')).toBeDisabled();
  });

  it('H4 · Seçilen adet azaltılabilir', async () => {
    // Verilen: 2 Mercimek seçili
    await openItemPayment();
    await click('Mercimek Çorbası artır');
    await click('Mercimek Çorbası artır');

    // Ne zaman: kasiyer birini çıkarır
    await click('Mercimek Çorbası azalt');

    // O zaman
    expect(picker().getByText('1 / 2')).toBeInTheDocument();
  });

  it('H4 · Ürün seçilmeden ödeme kaydedilemez', async () => {
    // Verilen: adisyon açık
    // Ne zaman: kasiyer "Ürün seçerek"e geçer, ürün seçmez
    await openItemPayment();

    // O zaman
    expect(button('Ödemeyi kaydet')).toBeDisabled();
  });

  it('H4 · Seçim değişince önceki seçimin geciken tutarı gösterilmez', async () => {
    // Verilen: 1 Mercimek'in tutarı henüz gelmedi
    let replyFirst!: (response: Response) => void;
    await openItemPayment();
    quoteReturns((items) =>
      items[0].quantity === 1
        ? new Promise((resolve) => (replyFirst = resolve))
        : HttpResponse.json({ amount: 180 }));
    await click('Mercimek Çorbası artır');
    await waitFor(() => expect(replyFirst).toBeDefined());

    // Ne zaman: kasiyer ikincisini de seçer, ilk yanıt sonradan gelir
    await click('Mercimek Çorbası artır');
    await picker().findByText('180,00 TL');
    replyFirst(HttpResponse.json({ amount: 90 }));
    await act(() => new Promise((resolve) => setTimeout(resolve, 50)));

    // O zaman
    expect(picker().getByText('180,00 TL')).toBeInTheDocument();
  });

  it('H4 · Seçim değişince yeni tutar gelmeden ödeme kaydedilemez', async () => {
    // Verilen: 1 Mercimek'in tutarı ekranda; sunucu 2 Mercimek'in tutarını henüz dönmüyor
    await openItemPayment();
    await click('Mercimek Çorbası artır');
    await picker().findByText('90,00 TL');
    quoteReturns(() => new Promise(() => {}));

    // Ne zaman: kasiyer ikincisini de seçer
    await click('Mercimek Çorbası artır');

    // O zaman
    expect(button('Ödemeyi kaydet')).toBeDisabled();
  });

  it('H4 AC2 · Seçilenlerin tutarı kalandan fazlaysa ödeme kaydedilmez', async () => {
    // Verilen: kalan 115 TL, seçilen 2 Mercimek 180 TL
    await openItemPayment();
    await click('Mercimek Çorbası artır');
    await click('Mercimek Çorbası artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Tutar kalan tutardan fazla olamaz.');
  });

  it.each([
    ['ürün başka kasada ödendiyse', 'ORDER_ITEM_NOT_PAYABLE'],
    ['adisyon başka kasada kapandıysa', 'BILL_CLOSED'],
  ])('H4 · Tutar sorulurken %s bu yazar', async (_name, code) => {
    // Verilen: sunucu seçimi kabul etmiyor
    await openItemPayment();
    quoteReturns(() => problem(409, code));

    // Ne zaman: kasiyer 1 Ayran seçer
    await click('Ayran artır');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Seçilen ürünlerden bazıları artık ödenemiyor');
  });

  it('H4 · Seçilen ürün artık ödenemiyorsa adisyon yenilenir', async () => {
    // Verilen: 1 Mercimek başka kasada ödendi, bu ekran henüz bilmiyor
    await openItemPayment();
    quoteReturns(() => problem(409, 'ORDER_ITEM_NOT_PAYABLE'));
    billReturns({ items: oneSoupPaid });

    // Ne zaman: kasiyer Mercimek seçer
    await click('Mercimek Çorbası artır');

    // O zaman
    expect(await screen.findByText('1 adedi ödendi')).toBeInTheDocument();
  });

  it('H4 · Ödeme gönderilirken ürün başka kasada ödendiyse bu yazar', async () => {
    // Verilen: tutar geldi, o sırada ürün başka kasada ödendi
    await openItemPayment();
    server.use(http.post('/api/bills/310/payments', () => problem(409, 'ORDER_ITEM_NOT_PAYABLE')));
    await click('Ayran artır');

    // Ne zaman: kasiyer ödemeyi kaydeder
    await pay();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Seçilen ürünlerden bazıları artık ödenemiyor');
  });

  it('H4 · Tutar alınamazsa hata yazar', async () => {
    // Verilen: sunucu hata veriyor
    await openItemPayment();
    quoteReturns(() => problem(500));

    // Ne zaman: kasiyer 1 Ayran seçer
    await click('Ayran artır');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Seçilenlerin tutarı alınamadı.');
  });

  it('H4 · "Tekrar dene" tutarı yeniden sorar', async () => {
    // Verilen: tutar alınamadı, sunucu düzeldi
    await openItemPayment();
    quoteReturns(() => problem(500));
    await click('Ayran artır');
    await screen.findByRole('alert');
    quoteReturns(() => HttpResponse.json({ amount: 35 }));

    // Ne zaman: kasiyer yeniden dener
    await click('Tekrar dene');

    // O zaman
    expect(await picker().findByText('35,00 TL')).toBeInTheDocument();
  });

  it('H4 · Yanıtı alınamayan ürün ödemesi aynı anahtarla tekrar gönderilir', async () => {
    // Verilen: ilk denemenin yanıtı kayboldu
    const keys: (string | null)[] = [];
    const fail = (response: () => Response) =>
      server.use(http.post('/api/bills/310/payments', ({ request }) => {
        keys.push(request.headers.get('Idempotency-Key'));
        return response();
      }));
    await openItemPayment();
    fail(() => HttpResponse.error());
    await click('Ayran artır');
    await pay();
    await screen.findByText(/Sunucuya ulaşılamadı/);
    fail(() => problem(500));

    // Ne zaman: kasiyer yeniden kaydeder
    await pay();
    await screen.findByText(/Ödeme kaydı doğrulanamadı/);

    // O zaman
    expect(keys[1]).toBe(keys[0]);
  });

  it('H4 · Yanıtı kaybolan ürün ödemesi, kalan adet azalsa da ikinci kez kaydedilmez', async () => {
    // Verilen: 3 Mercimek'ten 2'sinin ödemesi sunucuda kaydedildi ama yanıtı kayboldu; adisyonda 1 Mercimek kaldı
    const soups = { ...openBill.items[0], quantity: 3, lineTotal: 270 };
    const payment = { ...openBill.payments[0], id: 7002, amount: 180, items: [{ orderItemId: 5001, quantity: 2 }] };
    const before = { ...openBill, items: [soups], payments: [], total: 270, paid: 0, remaining: 270 };
    const after = {
      ...before, items: [{ ...soups, paidQuantity: 2 }], payments: [payment], paid: 180, remaining: 90,
    };
    const recorded = new Set<string | null>();
    billReturns(before);
    server.use(http.post('/api/bills/310/payments', ({ request }) => {
      const key = request.headers.get('Idempotency-Key');
      const repeated = recorded.has(key);
      recorded.add(key);
      billReturns(after);
      return repeated ? HttpResponse.json({ payment, bill: after }, { status: 201 }) : HttpResponse.error();
    }));
    quoteReturns((items) => HttpResponse.json({ amount: items[0].quantity * 90 }));
    await openItemPayment();
    await click('Mercimek Çorbası artır');
    await click('Mercimek Çorbası artır');
    await pay();
    await picker().findByText('1 / 1');

    // Ne zaman: kasiyer yeniden kaydeder
    await pay();

    // O zaman
    expect(await screen.findByText(/Bu ödeme daha önce kaydedilmişti/)).toBeInTheDocument();
  });

  it('H4 · Seçilenlerin bir kısmı başka kasada ödendiyse kalan adet ödenebilir', async () => {
    // Verilen: 2 Mercimek seçili; biri başka kasada ödendiği için sunucu ödemeyi reddetti
    const sent: unknown[] = [];
    await openItemPayment();
    server.use(http.post('/api/bills/310/payments', async ({ request }) => {
      sent.push(((await request.json()) as { items: PaymentItem[] }).items);
      billReturns({ items: oneSoupPaid });
      return problem(409, 'ORDER_ITEM_NOT_PAYABLE');
    }));
    await click('Mercimek Çorbası artır');
    await click('Mercimek Çorbası artır');
    await pay();
    await picker().findByText('1 / 1');

    // Ne zaman: kasiyer kalan adetle yeniden kaydeder
    await pay();

    // O zaman
    await waitFor(() => expect(sent[1]).toEqual([{ orderItemId: 5001, quantity: 1 }]));
  });

  it('H4 · Ürün başka kasada ödenince seçili adet azalır', async () => {
    // Verilen: 2 Mercimek seçili
    await openItemPayment();
    await click('Mercimek Çorbası artır');
    await click('Mercimek Çorbası artır');
    billReturns({ items: oneSoupPaid });

    // Ne zaman: başka bir kasa 1 Mercimek'in ödemesini alır
    act(() => fakeHub.current.emit(HubEvents.PaymentRecorded, {
      billId: 310, tableNo: 7, paymentId: 7002, method: 'Card', amount: 90, remaining: 25, billStatus: 'Open',
    }));

    // O zaman
    expect(await picker().findByText('1 / 1')).toBeInTheDocument();
  });

  it('H4 · Ödenmemiş ürün kalmadıysa tutar girilmesi istenir', async () => {
    // Verilen: bütün ürünler seçilerek ödenmiş ama kalan tutar var (Bölüm 4, madde 42)
    billReturns({ items: openBill.items.map((item) => ({ ...item, paidQuantity: item.quantity })) });

    // Ne zaman: kasiyer "Ürün seçerek"e geçer
    await openItemPayment();

    // O zaman
    expect(screen.getByText(/Ödenmemiş ürün yok/)).toBeInTheDocument();
  });

  it('H12 · Ödenecek ürünlerin adı seçili dilde görünür', async () => {
    // Verilen: ürün seçimi açık
    await openItemPayment();

    // Ne zaman: dil İngilizce yapılır
    await act(() => changeLanguage('en'));

    // O zaman
    expect(within(screen.getByRole('group', { name: 'Items to pay' })).getByText('Lentil Soup')).toBeInTheDocument();
  });
});
