import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, staff } from '../../mocks/data';
import { createBillHandlers } from '../../mocks/handlers/bills';
import { server } from '../../mocks/server';
import type { Bill } from '../../shared/contract';
import { saveSession } from '../auth/session';

/** Masa 7'nin adisyonunu açar: toplam 215 TL, 100 TL nakit ödenmiş, kalan 115 TL. */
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

const payments = () => within(screen.getByRole('region', { name: 'Ödemeler' }));
const button = (name: string) => screen.getByRole('button', { name });
const click = (name: string) => userEvent.click(button(name));
const type = (label: string, text: string) => userEvent.type(screen.getByLabelText(label), text);

async function retype(label: string, text: string) {
  await userEvent.clear(screen.getByLabelText(label));
  await type(label, text);
}

async function cancel(pin = '1234') {
  await click('Ödemeyi iptal et');
  if (pin) await type("Yönetici onay PIN'i", pin);
  await type('Ödeme iptal nedeni', 'Yanlış masaya girildi.');
  await click('İptali onayla');
}

/** Düzeltme formunu doldurur; tutar ve yöntem değişiklikleri önceden yapılır. */
async function correct(pin = '1234') {
  if (pin) await type("Yönetici onay PIN'i", pin);
  await type('Ödeme düzeltme nedeni', 'Müşteri kartla ödedi.');
  await click('Yeni ödemeleri kaydet');
}

function billReturns(changes: Partial<Bill>) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));
}

/** İptal ve düzeltme isteklerini yanıtlar, gelenleri toplar. */
function changesReturn(reply: () => Response | Promise<Response>) {
  const sent: { url: string; body: unknown; key: string | null }[] = [];
  const handle = async ({ request }: { request: Request }) => {
    sent.push({
      url: new URL(request.url).pathname, body: await request.json(), key: request.headers.get('Idempotency-Key'),
    });
    return reply();
  };
  server.use(http.post('/api/payments/:id/cancel', handle), http.post('/api/payments/:id/correct', handle));
  return sent;
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });
const unchanged = () => HttpResponse.json({ bill: openBill });

describe('Kasa · ödeme iptali (H4)', () => {
  beforeEach(() => server.use(...createBillHandlers()));
  afterEach(() => sessionStorage.clear());

  it('B4-M38 · Kasiyerin iptali neden ve yönetici PIN\'iyle gönderilir', async () => {
    // Verilen: 100 TL nakit ödeme var
    const sent = changesReturn(unchanged);
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    await waitFor(() => expect(sent).toEqual([{
      url: '/api/payments/7001/cancel', body: { reason: 'Yanlış masaya girildi.', approvalPin: '1234' }, key: null,
    }]));
  });

  it('B4-M38 · Yönetici PIN girmeden iptal eder', async () => {
    // Verilen: 100 TL nakit ödeme var
    const sent = changesReturn(unchanged);
    await openBillPage('yonetici');

    // Ne zaman: yönetici ödemeyi iptal eder
    await cancel('');

    // O zaman
    await waitFor(() => expect(sent[0]?.body).toEqual({ reason: 'Yanlış masaya girildi.' }));
  });

  it('B4-M36 · İptal edilen ödeme nedeniyle listede kalır', async () => {
    // Verilen: 100 TL nakit ödeme var
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    expect(await payments().findByText('İptal edildi: Yanlış masaya girildi.')).toBeInTheDocument();
  });

  it('B4-M36 · İptalden sonra kalan tutar artar', async () => {
    // Verilen: kalan 115 TL
    await openBillPage();

    // Ne zaman: kasiyer 100 TL'lik ödemeyi iptal eder
    await cancel();

    // O zaman
    await waitFor(() => expect(screen.getByText('Kalan').nextElementSibling).toHaveTextContent('215,00 TL'));
  });

  it('B4-M39 · Kapanmış adisyonun ödemesi iptal edilince adisyon yeniden açılır', async () => {
    // Verilen: hesabın tamamı ödenmiş, adisyon kapanmış
    const payment = { ...openBill.payments[0], amount: 215 };
    billReturns({ status: 'Closed', payments: [payment], paid: 215, remaining: 0 });
    changesReturn(() => {
      const reopened = { payments: [], paid: 0, remaining: 215 };
      billReturns(reopened);
      return HttpResponse.json({ bill: { ...openBill, ...reopened } });
    });
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByText('Açık')).toBeInTheDocument();
  });

  it('B4-M36 · İptal edilmiş ödeme yeniden iptal edilemez', async () => {
    // Verilen: tek ödeme iptal edilmiş
    const payment = { ...openBill.payments[0], cancelledAt: '2026-12-05T17:20:00Z', cancelReason: 'Yanlış masa' };
    billReturns({ payments: [payment], paid: 0, remaining: 215 });

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(screen.queryByRole('button', { name: 'Ödemeyi iptal et' })).not.toBeInTheDocument();
  });

  it.each(['Ödemeyi iptal et', 'Ödemeyi düzelt'])('Bölüm 6 · Garson "%s" düğmesini görmez', async (name) => {
    // Verilen: 100 TL nakit ödeme var
    // Ne zaman: garson adisyonu açar
    await openBillPage('garson1');

    // O zaman
    expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
  });

  it.each(['', '123', '12a4'])('B1.3 · 4 rakam olmayan PIN ("%s") gönderilmez', async (pin) => {
    // Verilen: 100 TL nakit ödeme var
    await openBillPage();

    // Ne zaman: kasiyer geçersiz PIN'le iptal etmeyi dener
    await cancel(pin);

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent("Yönetici onay PIN'i 4 rakam olmalı.");
  });

  it('H4 · Neden yazılmadan ödeme iptal edilmez', async () => {
    // Verilen: kasiyer PIN'i girdi
    await openBillPage();
    await click('Ödemeyi iptal et');
    await type("Yönetici onay PIN'i", '1234');

    // Ne zaman: nedeni yazmadan onaylar
    await click('İptali onayla');

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Neden en az 3 karakter olmalı.');
  });

  it('B4-M38 · Hatalı PIN\'de ödeme iptal edilmez (403 INVALID_APPROVAL_PIN)', async () => {
    // Verilen: doğru PIN 1234
    await openBillPage();

    // Ne zaman: kasiyer başka bir PIN girer
    await cancel('9999');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent("Yönetici onay PIN'i hatalı.");
  });

  it('B4-M38 · Denemeden sonra PIN ekranda kalmaz', async () => {
    // Verilen: doğru PIN 1234
    await openBillPage();

    // Ne zaman: kasiyer hatalı PIN girer
    await cancel('9999');
    await screen.findByRole('alert');

    // O zaman
    expect(screen.getByLabelText("Yönetici onay PIN'i")).toHaveValue('');
  });

  it('B4-M38 · Hatalı PIN\'den sonra yazılan neden silinmez', async () => {
    // Verilen: doğru PIN 1234
    await openBillPage();

    // Ne zaman: kasiyer hatalı PIN girer
    await cancel('9999');
    await screen.findByRole('alert');

    // O zaman
    expect(screen.getByLabelText('Ödeme iptal nedeni')).toHaveValue('Yanlış masaya girildi.');
  });

  it.each([
    [409, 'PAYMENT_ALREADY_CANCELLED', 'Ödeme zaten iptal edilmiş'],
    [409, 'PAYMENT_OUTSIDE_BUSINESS_DAY', 'yalnızca kaydedildiği iş günü içinde'],
    [409, 'BUSINESS_DAY_CLOSED', 'İş günü kapatıldı'],
    [409, 'TABLE_HAS_OPEN_BILL', 'Masada başka açık adisyon var'],
    [409, 'TABLE_INACTIVE', 'Masa pasif'],
    [403, 'FORBIDDEN_ROLE', 'Ödemeyi değiştirme yetkiniz yok.'],
    [404, 'NOT_FOUND', 'Değişiklik doğrulanamadı.'],
    [500, undefined, 'Değişiklik doğrulanamadı.'],
  ])('H4 · İptal kabul edilmezse nedeni yazar (%s %s)', async (status, code, message) => {
    // Verilen: sunucu iptali kabul etmiyor
    changesReturn(() => problem(status, code));
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it('H4 · Sunucuya ulaşılamazsa listeye bakılması istenir', async () => {
    // Verilen: bağlantı yok
    changesReturn(() => HttpResponse.error());
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Değişiklik listede görünmüyorsa tekrar deneyin.');
  });

  it('H4 · İptal kabul edilmezse adisyon yenilenir', async () => {
    // Verilen: başka kasa kalanı 50 TL'ye indirmiş, bu ekran 115 TL gösteriyor
    changesReturn(() => {
      billReturns({ paid: 165, remaining: 50 });
      return problem(409, 'PAYMENT_ALREADY_CANCELLED');
    });
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();

    // O zaman
    expect(await screen.findByText('50,00 TL')).toBeInTheDocument();
  });

  it('H4 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    const sent = changesReturn(() => new Promise(() => {}));
    await openBillPage();

    // Ne zaman: kasiyer ödemeyi iptal eder
    await cancel();
    await waitFor(() => expect(sent).toHaveLength(1)); // Geciken istek sonraki teste karışmasın.

    // O zaman
    expect(button('İptali onayla')).toBeDisabled();
  });
});

describe('Kasa · ödeme düzeltmesi (H4)', () => {
  beforeEach(() => server.use(...createBillHandlers()));
  afterEach(() => sessionStorage.clear());

  it('B4-M37 · Form, ödemenin tutarı ve öbür yöntemle açılır; değiştirilmeden kaydedilebilir', async () => {
    // Verilen: 100 TL nakit girilmiş, müşteri kartla ödemiş
    const sent = changesReturn(unchanged);
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer formu olduğu gibi kaydeder
    await correct();

    // O zaman
    await waitFor(() => expect(sent[0]).toMatchObject({
      url: '/api/payments/7001/correct',
      body: { reason: 'Müşteri kartla ödedi.', approvalPin: '1234', payments: [{ method: 'Card', amount: 100 }] },
    }));
  });

  it('B4-M37 · Ödeme nakit ve karta bölünebilir', async () => {
    // Verilen: 100 TL nakit ödeme var
    const sent = changesReturn(unchanged);
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer 60 TL kart, 40 TL nakit yazar
    await retype('1. ödeme tutarı', '60');
    await click('Ödeme ekle');
    await type('2. ödeme tutarı', '40');
    await correct();

    // O zaman
    await waitFor(() => expect(sent[0]?.body).toMatchObject({
      payments: [{ method: 'Card', amount: 60 }, { method: 'Cash', amount: 40 }],
    }));
  });

  it('B4-M37 · Yeni ödemenin yöntemi değiştirilebilir', async () => {
    // Verilen: form kart seçili açıldı
    const sent = changesReturn(unchanged);
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer nakit seçer
    await userEvent.selectOptions(screen.getByLabelText('1. ödeme yöntemi'), 'Nakit');
    await correct();

    // O zaman
    await waitFor(() => expect(sent[0]?.body).toMatchObject({ payments: [{ method: 'Cash', amount: 100 }] }));
  });

  it('B4-M37 · Eklenen ödeme satırı kaldırılabilir', async () => {
    // Verilen: ikinci satır eklendi
    await openBillPage();
    await click('Ödemeyi düzelt');
    await click('Ödeme ekle');

    // Ne zaman: kasiyer ikinci satırı kaldırır
    await click('2. ödemeyi kaldır');

    // O zaman
    expect(screen.queryByLabelText('2. ödeme tutarı')).not.toBeInTheDocument();
  });

  it('B4-M37 · Düzeltmeden sonra yeni ödeme listede görünür', async () => {
    // Verilen: 100 TL nakit ödeme var
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer karta çevirir
    await correct();

    // O zaman
    expect(await payments().findByText('Düzeltmeyle girildi')).toBeInTheDocument();
  });

  it('B4-M37 · Toplam eski tutara eşit değilse nedeni yazar (400 VALIDATION_FAILED)', async () => {
    // Verilen: ödeme 100 TL
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer 90 TL yazar
    await retype('1. ödeme tutarı', '90');
    await correct();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('toplamı eski ödemenin tutarına eşit olmalı');
  });

  it('H4 · Geçersiz tutar gönderilmez', async () => {
    // Verilen: düzeltme formu açık
    await openBillPage();
    await click('Ödemeyi düzelt');

    // Ne zaman: kasiyer tutarı boş bırakır
    await userEvent.clear(screen.getByLabelText('1. ödeme tutarı'));
    await correct();

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Geçerli bir tutar girin');
  });

  it('B4-M37 · Kapanmış adisyonda da ödeme düzeltilebilir', async () => {
    // Verilen: adisyon kapanmış
    billReturns({ status: 'Closed', paid: 215, remaining: 0 });

    // Ne zaman: kasiyer adisyonu açar
    await openBillPage();

    // O zaman
    expect(button('Ödemeyi düzelt')).toBeInTheDocument();
  });

  it.each([
    ['Aynı düzeltme tekrar denenince aynı anahtar gönderilir', '100', 1],
    ['Tutar değişince yeni anahtar gönderilir', '60', 2],
  ])('B4-M12 · %s', async (_name, secondAmount, keyCount) => {
    // Verilen: ilk denemenin yanıtı alınamadı
    const replies = [HttpResponse.error(), problem(500)];
    const sent = changesReturn(() => replies.shift()!);
    await openBillPage();
    await click('Ödemeyi düzelt');
    await correct();
    await screen.findByText(/Sunucuya ulaşılamadı/);

    // Ne zaman: kasiyer yeniden kaydeder
    await retype('1. ödeme tutarı', secondAmount);
    await type("Yönetici onay PIN'i", '1234');
    await click('Yeni ödemeleri kaydet');
    await screen.findByText(/Değişiklik doğrulanamadı/);

    // O zaman
    expect(new Set(sent.map(({ key }) => key)).size).toBe(keyCount);
  });
});
