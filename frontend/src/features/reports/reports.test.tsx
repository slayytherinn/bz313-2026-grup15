import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { dailyReport, staff } from '../../mocks/data';
import { createReportHandlers } from '../../mocks/handlers/reports';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';
import type { DailyReport } from './api';
import { businessDay, formatDay } from './day';

const DAILY = '/yonetim/rapor?gun=2026-12-05';
const today = () => businessDay(new Date());

function open(path: string, username = 'yonetici') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });
const section = (name: string) => screen.findByRole('region', { name });
const click = async (name: string) => userEvent.click(await screen.findByRole('button', { name }));
const alert = () => screen.findByRole('alert');

/** Tutar listesindeki satırın değeri: "Nakit" → "600,00 TL" */
async function amountOf(region: string, label: string) {
  return within(await section(region)).getByText(label).nextElementSibling?.textContent;
}

function dailyReturns(changes: Partial<DailyReport>) {
  server.use(http.get('/api/reports/daily', () => HttpResponse.json({ ...dailyReport, ...changes })));
}

async function chooseDay(day: string) {
  fireEvent.change(await screen.findByLabelText('İş günü'), { target: { value: day } });
  await click('Göster');
}

beforeEach(() => server.use(...createReportHandlers()));
afterEach(() => sessionStorage.clear());

describe('Yönetim · gün sonu raporu (H15)', () => {
  it.each([
    ['Toplam satış', '950,00 TL'],
    ['Nakit', '600,00 TL'],
    ['Kart', '350,00 TL'],
    ['Reddedilen sipariş', '1'],
  ])('H15 AC1 · Rapordaki değer: %s', async (label, value) => {
    // Verilen: 600 TL nakit, 350 TL kart kaydedilmiş, bir sipariş reddedilmiş
    // Ne zaman: yönetici raporu açar
    open(DAILY);

    // O zaman
    expect(await amountOf('Satış', label)).toBe(value);
  });

  it('H15 · Ürünün satış adedi ve tutarı yazar', async () => {
    // Verilen: 12 Mercimek Çorbası satılmış
    // Ne zaman: yönetici raporu açar
    open(DAILY);

    // O zaman
    expect(within(await section('Ürün satışları')).getByText('Mercimek Çorbası').closest('li'))
      .toHaveTextContent('12Mercimek Çorbası1.080,00 TL');
  });

  it('H15 · En çok satan ürün yazar', async () => {
    // Verilen: en çok Mercimek Çorbası satılmış
    // Ne zaman: yönetici raporu açar
    open(DAILY);

    // O zaman
    expect(await screen.findByText('En çok satan: Mercimek Çorbası (12 adet)')).toBeInTheDocument();
  });

  it('H15 AC2 · Bugün ödeme yoksa "Bugün kayıtlı ödeme yok" yazar', async () => {
    // Verilen: bugün hiç ödeme kaydedilmemiş
    dailyReturns({ cashTotal: 0, cardTotal: 0, grandTotal: 0, products: [], topProduct: null });

    // Ne zaman: yönetici gün seçmeden raporu açar
    open('/yonetim/rapor');

    // O zaman
    expect(await screen.findByText('Bugün kayıtlı ödeme yok')).toBeInTheDocument();
  });

  it('H15 AC2 · Ödeme olmayan günde toplam 0,00 TL görünür', async () => {
    // Verilen: o gün hiç ödeme kaydedilmemiş
    dailyReturns({ cashTotal: 0, cardTotal: 0, grandTotal: 0, products: [], topProduct: null });

    // Ne zaman: yönetici raporu açar
    open(DAILY);

    // O zaman
    expect(await amountOf('Satış', 'Toplam satış')).toBe('0,00 TL');
  });

  it('H15 AC3 · Kasiyer raporu açamaz, "Erişim yok" görür', async () => {
    // Verilen: kasiyer giriş yapmış
    // Ne zaman: raporu açmaya çalışır
    open(DAILY, 'kasa1');

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it('B5.4 · Yönetim ana sayfasından rapora gidilir', async () => {
    // Verilen: yönetici yönetim ana sayfasında
    open('/yonetim');

    // Ne zaman: "Gün sonu raporu"na basar
    await userEvent.click(await screen.findByRole('link', { name: 'Gün sonu raporu' }));

    // O zaman
    expect(await section('Satış')).toBeInTheDocument();
  });

  it('B5.4 · Yüklenemeyen rapor tekrar denenebilir', async () => {
    // Verilen: rapor yüklenemedi
    server.use(http.get('/api/reports/daily', () => problem(500), { once: true }));
    open(DAILY);

    // Ne zaman: yönetici tekrar dener
    await click('Tekrar dene');

    // O zaman
    expect(await section('Satış')).toBeInTheDocument();
  });

  it('B5.4 · Sunucu günü kabul etmezse nedeni yazar (400 VALIDATION_FAILED)', async () => {
    // Verilen: sunucunun saati geride, gün orada henüz başlamamış
    server.use(http.get('/api/reports/daily', () => problem(400, 'VALIDATION_FAILED')));

    // Ne zaman: yönetici raporu açar
    open(DAILY);

    // O zaman
    expect(await alert()).toHaveTextContent('Bugün ya da geçmiş bir gün seçin.');
  });
});

describe('Yönetim · rapor günü seçme (Bölüm 1, iş günü)', () => {
  /** Sunucudan istenen günleri toplar. */
  function askedDays() {
    const days: (string | null)[] = [];
    server.use(http.get('/api/reports/daily', ({ request }) => {
      days.push(new URL(request.url).searchParams.get('date'));
      return HttpResponse.json(dailyReport);
    }));
    return days;
  }

  it.each([
    ['gün yazmıyorsa', ''],
    ['gün geçersizse', '?gun=2026-02-30'],
    ['gün ilerideyse', '?gun=2999-01-01'],
  ])('B1 · Adreste %s bugünün iş günü istenir', async (_name, query) => {
    // Verilen: adreste geçerli bir gün yok
    const days = askedDays();

    // Ne zaman: yönetici raporu açar
    open(`/yonetim/rapor${query}`);
    await section('Satış');

    // O zaman
    expect(days).toEqual([today()]);
  });

  it('B5.4 · Seçilen günün raporu istenir', async () => {
    // Verilen: 5 Aralık'ın raporu açık
    const days = askedDays();
    open(DAILY);
    await section('Satış');

    // Ne zaman: yönetici 3 Aralık'ı seçer
    await chooseDay('2026-12-03');

    // O zaman
    await waitFor(() => expect(days).toEqual(['2026-12-05', '2026-12-03']));
  });

  it('B5.4 · İleri bir gün seçilemez', async () => {
    // Verilen: rapor açık
    open(DAILY);

    // Ne zaman: yönetici ileri bir gün seçer
    await chooseDay('2999-01-01');

    // O zaman
    expect(await alert()).toHaveTextContent('Bugün ya da geçmiş bir gün seçin.');
  });

  it('B5.4 · İleri bir gün seçilince ekrandaki gün değişmez', async () => {
    // Verilen: 5 Aralık'ın raporu açık
    open(DAILY);

    // Ne zaman: yönetici ileri bir gün seçer
    await chooseDay('2999-01-01');

    // O zaman
    expect(screen.getByRole('heading', { name: '05.12.2026' })).toBeInTheDocument();
  });

  it('B5.4 · Yeni günün raporu gelene kadar önceki günün tutarları görünmez', async () => {
    // Verilen: 5 Aralık'ın raporu ekranda; sonraki yanıt gelmiyor
    open(DAILY);
    await section('Satış');
    server.use(http.get('/api/reports/daily', () => new Promise(() => {})));

    // Ne zaman: yönetici 3 Aralık'ı seçer
    await chooseDay('2026-12-03');
    await screen.findByRole('heading', { name: '03.12.2026' });

    // O zaman
    expect(screen.queryByRole('region', { name: 'Satış' })).not.toBeInTheDocument();
  });

  it('B1 · Bugünün iş günü "Bugün" diye belirtilir', async () => {
    // Verilen: gün seçilmemiş
    // Ne zaman: yönetici raporu açar
    open('/yonetim/rapor');

    // O zaman
    expect(await screen.findByRole('heading', { name: `${formatDay(today())} · Bugün` })).toBeInTheDocument();
  });
});

describe('Yönetim · günü kapatma (Bölüm 4, madde 44–46)', () => {
  async function close() {
    await click('Günü kapat');
    await click('Evet, günü kapat');
  }

  it('B4-M44 · Gün kapatılınca kimin ve ne zaman kapattığı yazar', async () => {
    // Verilen: 5 Aralık kapatılmamış
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();

    // O zaman
    expect(await screen.findByText('Bu gün kapatıldı: 01.40 · Yönetici. Rapor değişmez.')).toBeInTheDocument();
  });

  it('B4-M44 · Ekrandaki gün kapatılır', async () => {
    // Verilen: 5 Aralık'ın raporu açık
    const closed: unknown[] = [];
    server.use(http.post('/api/reports/daily/:date/close', ({ params }) => {
      closed.push(params.date);
      return new HttpResponse(null, { status: 201 });
    }));
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();

    // O zaman
    await waitFor(() => expect(closed).toEqual(['2026-12-05']));
  });

  it('B4-M44 · Vazgeçilirse gün kapatılmaz', async () => {
    // Verilen: yönetici "Günü kapat"a basmış
    open(DAILY);
    await click('Günü kapat');

    // Ne zaman: vazgeçer
    await click('Vazgeç');

    // O zaman
    expect(screen.queryByRole('button', { name: 'Evet, günü kapat' })).not.toBeInTheDocument();
  });

  it('B4-M46 · Kapatılmış gün yeniden kapatılamaz', async () => {
    // Verilen: gün kapatılmış
    dailyReturns({ isClosed: true, closedAt: '2026-12-05T22:40:00Z', closedBy: { id: 1, fullName: 'Yönetici' } });

    // Ne zaman: yönetici raporu açar
    open(DAILY);
    await section('Satış');

    // O zaman
    expect(screen.queryByRole('button', { name: 'Günü kapat' })).not.toBeInTheDocument();
  });

  it('B4-M45 · Bugün kapatılırken sipariş alınamayacağı yazar', async () => {
    // Verilen: bugünün raporu açık
    open('/yonetim/rapor');

    // Ne zaman: yönetici "Günü kapat"a basar
    await click('Günü kapat');

    // O zaman
    expect(screen.getByText(/05.00'e kadar masalardan sipariş alınamaz/)).toBeInTheDocument();
  });

  it.each([
    [409, 'DAY_HAS_OPEN_BILLS', 'Gün kapatılamadı: açık adisyon ya da onay bekleyen sipariş var.'],
    [409, 'DAY_ALREADY_CLOSED', 'Bu gün daha önce kapatılmış.'],
    [403, 'FORBIDDEN_ROLE', 'Günü kapatma yetkiniz yok.'],
    [400, 'VALIDATION_FAILED', 'Bugün ya da geçmiş bir gün seçin.'],
    [500, undefined, 'Günün kapandığı doğrulanamadı.'],
  ])('B5.4 · Gün kapatılamazsa nedeni yazar (%s %s)', async (status, code, message) => {
    // Verilen: sunucu kapatmayı kabul etmiyor
    server.use(http.post('/api/reports/daily/2026-12-05/close', () => problem(status, code)));
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();

    // O zaman
    expect(await alert()).toHaveTextContent(message);
  });

  it('B5.4 · Sunucuya ulaşılamazsa tekrar denenmesi istenir', async () => {
    // Verilen: bağlantı yok
    server.use(http.post('/api/reports/daily/2026-12-05/close', () => HttpResponse.error()));
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();

    // O zaman
    expect(await alert()).toHaveTextContent('Sunucuya ulaşılamadı.');
  });

  it('B4-M44 · Yanıtı kaybolan kapatma gerçekleştiyse gün kapanmış görünür', async () => {
    // Verilen: gün kapandı ama yanıtı ulaşmadı
    server.use(http.post('/api/reports/daily/2026-12-05/close', () => {
      dailyReturns({ isClosed: true, closedAt: '2026-12-05T22:40:00Z', closedBy: { id: 1, fullName: 'Yönetici' } });
      return HttpResponse.error();
    }));
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();

    // O zaman
    expect(await screen.findByText(/Bu gün kapatıldı/)).toBeInTheDocument();
  });

  it('B4-M44 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    let received = false;
    server.use(http.post('/api/reports/daily/2026-12-05/close', () => {
      received = true;
      return new Promise(() => {});
    }));
    open(DAILY);

    // Ne zaman: yönetici günü kapatır
    await close();
    await waitFor(() => expect(received).toBe(true));

    // O zaman
    expect(screen.getByRole('button', { name: 'Evet, günü kapat' })).toBeDisabled();
  });
});
