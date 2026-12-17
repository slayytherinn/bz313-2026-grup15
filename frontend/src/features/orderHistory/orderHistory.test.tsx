import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, orderHistory, staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import { saveSession } from '../auth/session';
import type { OrderHistoryEntry } from './api';

const HISTORY = '/yonetim/siparis/42/gecmis';
const BILL = '/kasa/adisyon/310';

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

const example: OrderHistoryEntry = orderHistory.entries[0];

function historyReturns(...entries: OrderHistoryEntry[]) {
  server.use(http.get('/api/orders/42/history', () => HttpResponse.json({ orderId: 42, entries })));
}

describe('Sipariş değişiklik geçmişi (H10)', () => {
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H10 AC1 · Değişiklik saat, kullanıcı, açıklama ve tutar etkisiyle görünür', async () => {
    // Verilen: kasa1 onaylanmış siparişten 1 Ayran çıkardı
    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByText('19.45 · kasa1 · 1 × Ayran çıkarıldı (–35,00 TL)')).toBeInTheDocument();
  });

  it('H10 AC1 · Değişikliğin nedeni yazar', async () => {
    // Verilen: kasiyer düzeltirken neden yazdı
    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByText('Neden: Müşteri ayranı istemedi.')).toBeInTheDocument();
  });

  it('H10 · Tutarı artıran değişiklik + ile yazılır', async () => {
    // Verilen: siparişe 1 Ayran eklendi
    historyReturns({ ...example, description: '1 × Ayran eklendi', amountChange: 35 });

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByText('19.45 · kasa1 · 1 × Ayran eklendi (+35,00 TL)')).toBeInTheDocument();
  });

  it('H10 · Tutarı değiştirmeyen kayıtta tutar yazmaz', async () => {
    // Verilen: kaydın tutara etkisi yok
    historyReturns({ ...example, amountChange: 0 });

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByText('19.45 · kasa1 · 1 × Ayran çıkarıldı')).toBeInTheDocument();
  });

  it('H10 · Değişiklikler sunucudaki sırayla listelenir', async () => {
    // Verilen: önce Ayran çıkarıldı, sonra sipariş iptal edildi
    historyReturns(example, {
      ...example, at: '2026-12-05T17:00:00Z', action: 'OrderCancelled',
      description: 'Sipariş iptal edildi: 2 × Mercimek Çorbası', amountChange: -180,
    });

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    const lines = await screen.findAllByRole('listitem');
    expect(lines.map((line) => line.textContent!.slice(0, 5))).toEqual(['19.45', '20.00']);
  });

  it('H10 AC2 · Değişiklik yapılmamış siparişte bu yazar', async () => {
    // Verilen: siparişte değişiklik yok
    historyReturns();

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByText('Bu siparişte değişiklik yapılmadı')).toBeInTheDocument();
  });

  it.each(['kasa1', 'garson1'])('H10 AC3 · %s geçmişi açamaz', async (username) => {
    // Verilen: kullanıcı yönetici değil
    // Ne zaman: geçmişin adresini açar
    open(HISTORY, username);

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it('H10 AC3 · Kasiyer adisyonda geçmiş bağlantısını görmez', async () => {
    // Verilen: adisyonda 42 numaralı sipariş var
    // Ne zaman: kasiyer adisyonu açar
    open(BILL, 'kasa1');
    await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ });

    // O zaman
    expect(screen.queryByRole('link', { name: '#0042' })).not.toBeInTheDocument();
  });

  it('H10 · Yönetici geçmişi adisyondan açar', async () => {
    // Verilen: yönetici Masa 7'nin adisyonunda
    open(BILL);

    // Ne zaman: siparişin numarasına basar
    await userEvent.click(await screen.findByRole('link', { name: '#0042' }));

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Sipariş #0042 · Değişiklik geçmişi' })).toBeInTheDocument();
  });

  it('H10 · Kapanmış adisyondaki siparişin geçmişi de açılabilir', async () => {
    // Verilen: adisyon kapanmış
    server.use(http.get('/api/bills/310', () =>
      HttpResponse.json({ ...openBill, status: 'Closed', paid: 215, remaining: 0 })));

    // Ne zaman: yönetici adisyonu açar
    open(BILL);

    // O zaman
    expect(await screen.findByRole('link', { name: '#0042' })).toBeInTheDocument();
  });

  it('H10 · Geçmişten adisyona dönülür', async () => {
    // Verilen: geçmiş adisyondan açıldı
    open(BILL);
    await userEvent.click(await screen.findByRole('link', { name: '#0042' }));

    // Ne zaman: yönetici geri döner
    await userEvent.click(await screen.findByRole('link', { name: /Adisyona dön/ }));

    // O zaman
    expect(await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ })).toBeInTheDocument();
  });

  it('H10 · Olmayan sipariş bildirilir (404)', async () => {
    // Verilen: 99 numaralı sipariş yok
    // Ne zaman: yönetici geçmişini açar
    open('/yonetim/siparis/99/gecmis');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Sipariş bulunamadı.');
  });

  it.each([
    ['Yetki yoksa (403)', () => HttpResponse.json({ status: 403, code: 'FORBIDDEN_ROLE' }, { status: 403 })],
    ['Sunucu hata verirse (500)', () => HttpResponse.json({ status: 500 }, { status: 500 })],
    ['Sunucuya ulaşılamazsa', () => HttpResponse.error()],
  ])('H10 · %s geçmişin yüklenemediği yazar', async (_name, reply) => {
    // Verilen: sunucu geçmişi dönmüyor
    server.use(http.get('/api/orders/42/history', reply));

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Geçmiş yüklenemedi.');
  });

  it('H10 · Oturum geçersizse giriş ekranı açılır (401)', async () => {
    // Verilen: sunucu oturumu kabul etmiyor
    server.use(http.get('/api/orders/42/history', () => new HttpResponse(null, { status: 401 })));

    // Ne zaman: yönetici siparişin geçmişini açar
    open(HISTORY);

    // O zaman
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });

  it('H10 · "Tekrar dene" geçmişi yeniden yükler', async () => {
    // Verilen: ilk yükleme başarısız oldu, sunucu düzeldi
    server.use(http.get('/api/orders/42/history', () => HttpResponse.error()));
    open(HISTORY);
    await screen.findByRole('alert');
    historyReturns(example);

    // Ne zaman: yönetici yeniden dener
    await userEvent.click(screen.getByRole('button', { name: 'Tekrar dene' }));

    // O zaman
    expect(await screen.findByText(/1 × Ayran çıkarıldı/)).toBeInTheDocument();
  });

  it('H12 · Sayfa başlığı seçili dilde görünür', async () => {
    // Verilen: geçmiş açık
    open(HISTORY);
    await screen.findByText(/1 × Ayran çıkarıldı/);

    // Ne zaman: dil İngilizce yapılır
    await act(() => changeLanguage('en'));

    // O zaman
    expect(screen.getByRole('heading', { name: 'Order #0042 · Change history' })).toBeInTheDocument();
  });
});
