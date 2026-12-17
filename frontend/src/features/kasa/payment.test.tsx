import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, staff } from '../../mocks/data';
import { createBillHandlers } from '../../mocks/handlers/bills';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';

/** Masa 7'nin adisyonunu açar: toplam 215, ödenen 100, kalan 115 TL. */
async function openBillPage(username = 'kasa1') {
  const user = staff.find((s) => s.username === username)!;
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

const click = (name: string) => userEvent.click(screen.getByRole('button', { name }));

/** Tutarı yazıp "Ödemeyi kaydet"e basar. */
async function pay(amount: string) {
  const input = screen.getByLabelText('Tutar (TL)');
  await userEvent.clear(input);
  if (amount) await userEvent.type(input, amount);
  await click('Ödemeyi kaydet');
}

function paymentsReturn(reply: (key: string | null) => Response | Promise<Response>) {
  server.use(
    http.post('/api/bills/310/payments', ({ request }) => reply(request.headers.get('Idempotency-Key'))),
  );
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });

describe('Kasa · ödeme kaydı (H4)', () => {
  beforeEach(() => server.use(...createBillHandlers()));
  afterEach(() => sessionStorage.clear());

  it.each([
    ['50', '65,00 TL'],
    ['50,50', '64,50 TL'],
  ])('H4 AC1 · %s TL kaydedilince kalan %s olur', async (amount, remaining) => {
    // Verilen: kalan 115 TL
    await openBillPage();

    // Ne zaman: kasiyer tutarı nakit kaydeder
    await pay(amount);

    // O zaman
    expect(await screen.findByText(remaining)).toBeInTheDocument();
  });

  it('H4 AC1 · Ödeme seçilen yöntemle kaydedilir', async () => {
    // Verilen: kasiyer "Kart"ı seçti
    await openBillPage();
    await userEvent.click(screen.getByLabelText('Kart'));

    // Ne zaman: 50 TL kaydeder
    await pay('50');

    // O zaman
    const payments = screen.getByRole('region', { name: 'Ödemeler' });
    expect(await within(payments).findByText('Kart')).toBeInTheDocument();
  });

  it('H4 AC1 · Kalanın tamamı ödenince adisyon kapanır', async () => {
    // Verilen: kalan 115 TL
    await openBillPage();

    // Ne zaman: kasiyer kalanın tamamını kaydeder
    await click('Kalanın tamamı');
    await click('Ödemeyi kaydet');

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it.each([
    ['Kapanmış adisyonda', { status: 'Closed', paid: 215, remaining: 0 }],
    ['Onaylanmış ürünü olmayan adisyonda', { items: [], payments: [], total: 0, paid: 0, remaining: 0 }],
  ])('H4 AC1 · %s ödeme alanı görünmez', async (_name, changes) => {
    // Verilen: ödenecek tutar yok
    server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.queryByLabelText('Tutar (TL)')).not.toBeInTheDocument();
  });

  it('H4 · Art arda alınan aynı tutarda iki ödeme ayrı ayrı kaydedilir', async () => {
    // Verilen: ilk müşteri 50 TL ödedi, kalan 65 TL
    await openBillPage();
    await pay('50');
    await screen.findByText('65,00 TL');

    // Ne zaman: ikinci müşteri de 50 TL öder
    await pay('50');

    // O zaman
    expect(await screen.findByText('15,00 TL')).toBeInTheDocument();
  });

  it('H4 · Ödeme kaydedilince tutar alanı boşalır', async () => {
    // Verilen: kalan 115 TL
    await openBillPage();

    // Ne zaman: kasiyer 50 TL kaydeder
    await pay('50');
    await screen.findByText('65,00 TL');

    // O zaman
    expect(screen.getByLabelText('Tutar (TL)')).toHaveValue('');
  });

  it('H4 · Ödeme gönderilirken düğmeye ikinci kez basılamaz', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    let reply!: (response: Response) => void;
    await openBillPage();
    paymentsReturn(() => new Promise((resolve) => (reply = resolve)));

    // Ne zaman: kasiyer ödemeyi gönderir
    await pay('50');

    // O zaman
    expect(screen.getByRole('button', { name: 'Ödemeyi kaydet' })).toBeDisabled();
    await waitFor(() => expect(reply).toBeDefined());
    reply(problem(500));
    await screen.findByRole('alert');
  });

  it('H4 AC2 · Kalandan fazla tutar kaydedilmez, uyarı gösterilir', async () => {
    // Verilen: kalan 115 TL
    await openBillPage();

    // Ne zaman: kasiyer 200 TL girer
    await pay('200');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Tutar kalan tutardan fazla olamaz.');
  });

  it.each(['', '0', 'abc', '1.150', '10,555'])('H4 · Geçersiz tutar ("%s") gönderilmez', async (amount) => {
    // Verilen: adisyon açık
    await openBillPage();

    // Ne zaman: kasiyer geçersiz bir tutarla kaydetmeyi dener
    await pay(amount);

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Geçerli bir tutar girin');
  });

  it.each([
    ['Adisyon başka kasada kapandıysa', () => problem(409, 'BILL_CLOSED'), 'Adisyon kapanmış; bu ödeme kaydedilmedi.'],
    ['Hesabın ödeme yetkisi yoksa', () => problem(403, 'FORBIDDEN_ROLE'), 'Ödeme alma yetkiniz yok; bu ödeme kaydedilmedi.'],
    ['Sunucuya ulaşılamazsa', () => HttpResponse.error(), 'Sunucuya ulaşılamadı.'],
    ['Sunucu hata verirse', () => problem(500), 'Ödeme kaydı doğrulanamadı.'],
  ])('H4 · %s nedeni yazar', async (_name, reply, message) => {
    // Verilen: sunucu ödemeyi kaydetmiyor
    await openBillPage();
    paymentsReturn(reply);

    // Ne zaman: kasiyer ödeme kaydeder
    await pay('50');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it('H4 · Ödeme reddedilince adisyon yenilenir', async () => {
    // Verilen: başka bir kasa 50 TL aldı, bu ekran hâlâ 115 TL gösteriyor
    await openBillPage();
    server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, paid: 150, remaining: 65 })));

    // Ne zaman: kasiyer 200 TL kaydetmeyi dener
    await pay('200');

    // O zaman
    expect(await screen.findByText('65,00 TL')).toBeInTheDocument();
  });

  it.each([
    ['Aynı ödeme tekrar denenince aynı anahtar gönderilir', '50', 1],
    ['Tutar değişince yeni anahtar gönderilir', '60', 2],
  ])('H4 · %s', async (_name, secondAmount, keyCount) => {
    // Verilen: 50 TL'lik ödemenin yanıtı alınamadı
    const keys: (string | null)[] = [];
    await openBillPage();
    paymentsReturn((key) => {
      keys.push(key);
      return HttpResponse.error();
    });
    await pay('50');
    await screen.findByRole('alert');
    paymentsReturn((key) => {
      keys.push(key);
      return problem(500);
    });

    // Ne zaman: kasiyer yeniden kaydeder
    await pay(secondAmount);
    await screen.findByText(/Ödeme kaydı doğrulanamadı/);

    // O zaman
    expect(new Set(keys).size).toBe(keyCount);
  });

  it('H4 · Daha önce kaydedilmiş ödeme ikinci kez kaydedilmiş gibi gösterilmez', async () => {
    // Verilen: sunucu, listede zaten görünen ödemenin yanıtını dönüyor
    await openBillPage();
    paymentsReturn(() => HttpResponse.json({ payment: openBill.payments[0], bill: openBill }, { status: 201 }));

    // Ne zaman: kasiyer ödemeyi tekrar gönderir
    await pay('100');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Bu ödeme daha önce kaydedilmişti');
  });

  it('H4 AC3 · Yönetici ödeme alabilir', async () => {
    // Verilen: yönetici giriş yapmış
    // Ne zaman: adisyonu açar
    await openBillPage('yonetici');

    // O zaman
    expect(screen.getByRole('button', { name: 'Ödemeyi kaydet' })).toBeInTheDocument();
  });

  it('H4 AC3 · Garson ödeme alanını görmez', async () => {
    // Verilen: garson giriş yapmış
    // Ne zaman: adisyonu açar
    await openBillPage('garson1');

    // O zaman
    expect(screen.queryByRole('button', { name: 'Ödemeyi kaydet' })).not.toBeInTheDocument();
  });

  it('H4 AC3 · Oturumu geçersiz olan kasiyerin ödemesi kaydedilmez, giriş sayfası açılır', async () => {
    // Verilen: ekran açıkken oturumun süresi doldu
    await openBillPage();
    paymentsReturn(() => problem(401));

    // Ne zaman: kasiyer ödeme kaydeder
    await pay('50');

    // O zaman
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});
