import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { openBill, pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { Bill, Payment } from '../../shared/contract';
import { changeLanguage } from '../../shared/i18n/setup';
import { saveSession } from '../auth/session';

function signIn() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
}

function open(path = '/kasa/adisyon/310') {
  render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

function serverReturns(changes: Partial<Bill>) {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({ ...openBill, ...changes })));
}

function serverFails() {
  server.use(http.get('/api/bills/310', () => HttpResponse.json({}, { status: 500 })));
}

const items = () => screen.findByRole('region', { name: 'Ürünler' });
const payments = () => screen.findByRole('region', { name: 'Ödemeler' });
const amount = async (label: string) => within(await items()).getByText(label).nextElementSibling;

describe('Kasa · adisyon ekranı (H4)', () => {
  beforeEach(signIn);
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H4 · Adisyondaki ürünler adet ve satır tutarıyla görünür', async () => {
    // Verilen: Masa 7'nin adisyonunda 2 Mercimek ve 1 Ayran var
    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    const lines = within(await items()).getAllByRole('listitem').map((line) => line.textContent);
    expect(lines).toEqual(['2Mercimek Çorbası180,00 TL', '1Ayran35,00 TL']);
  });

  it.each([
    ['Toplam', '215,00 TL'],
    ['Ödenen', '100,00 TL'],
    ['Kalan', '115,00 TL'],
  ])('H4 · %s tutarı görünür', async (label, expected) => {
    // Verilen: 215 TL'lik adisyona 100 TL ödenmiş
    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await amount(label)).toHaveTextContent(expected);
  });

  it('H4 · Kaydedilen ödeme yöntemi, saati, kaydedeni ve tutarıyla görünür', async () => {
    // Verilen: Ayşe Kaya saat 20.10'da 100 TL nakit almış
    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(within(await payments()).getByRole('listitem')).toHaveTextContent('Nakit20.10 · Ayşe Kaya100,00 TL');
  });

  it('H4 · İptal edilen ödeme nedeniyle birlikte listede kalır', async () => {
    // Verilen: 100 TL'lik ödeme iptal edilmiş
    const manager = { id: 1, fullName: 'Yönetici' };
    const cancelled: Payment = {
      ...openBill.payments[0], cancelledAt: '2026-12-05T17:20:00Z', cancelledBy: manager,
      cancelApprovedBy: manager, cancelReason: 'Yanlış masaya girildi.',
    };
    serverReturns({ payments: [cancelled], paid: 0, remaining: 215 });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(within(await payments()).getByRole('listitem')).toHaveTextContent('İptal edildi: Yanlış masaya girildi.');
  });

  it('H4 · Ödeme yoksa "Henüz ödeme yok" yazar', async () => {
    // Verilen: adisyona hiç ödeme yapılmamış
    serverReturns({ payments: [], paid: 0, remaining: 215 });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Henüz ödeme yok.')).toBeInTheDocument();
  });

  it('H17 · Aktarılan satırda geldiği masa yazar', async () => {
    // Verilen: Ayran, Masa 5'ten aktarılmış
    serverReturns({ items: [{ ...openBill.items[1], transferredFromTableNo: 5 }] });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Masa 5 adisyonundan aktarıldı')).toBeInTheDocument();
  });

  it('H4 · Onay bekleyen siparişin toplama girmediği belirtilir', async () => {
    // Verilen: adisyonda onaylanmamış bir sipariş var
    serverReturns({ pendingOrders: [pendingOrder] });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Onay bekleyen 1 sipariş var; toplama dahil değil.')).toBeInTheDocument();
  });

  it('H4 · Onaylanmış ürün yoksa bu belirtilir', async () => {
    // Verilen: masanın tek siparişi henüz onaylanmamış
    serverReturns({ items: [], payments: [], pendingOrders: [pendingOrder], total: 0, paid: 0, remaining: 0 });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Onaylanmış ürün yok.')).toBeInTheDocument();
  });

  it('H4 AC1 · Kapanan adisyon "Kapandı" görünür', async () => {
    // Verilen: hesabın tamamı ödenmiş
    serverReturns({ status: 'Closed', closedAt: '2026-12-05T17:30:00Z', paid: 215, remaining: 0 });

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Kapandı')).toBeInTheDocument();
  });

  it('H12 · Ürün adı seçili dilde görünür', async () => {
    // Verilen: ekran İngilizce
    await changeLanguage('en');

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByText('Lentil Soup')).toBeInTheDocument();
  });

  it('H4 · Olmayan adisyonda (404) "Adisyon bulunamadı" yazar', async () => {
    // Verilen: 999 numaralı adisyon yok
    // Ne zaman: adresi açılır
    open('/kasa/adisyon/999');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Adisyon bulunamadı.');
  });

  it('H4 · Adisyon yüklenemezse hata görünür', async () => {
    // Verilen: sunucu hata veriyor
    serverFails();

    // Ne zaman: kasiyer adisyonu açar
    open();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Adisyon yüklenemedi.');
  });

  it('H4 · "Tekrar dene" adisyonu yeniden yükler', async () => {
    // Verilen: ilk yükleme başarısız oldu, sunucu düzeldi
    serverFails();
    open();
    const retry = await screen.findByRole('button', { name: 'Tekrar dene' });
    serverReturns({});

    // Ne zaman: kasiyer yeniden dener
    await userEvent.click(retry);

    // O zaman: hatanın yerini adisyon alır
    expect(await screen.findByText('Mercimek Çorbası')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H4 · Sipariş kartından masanın adisyonu açılır', async () => {
    // Verilen: kasada Masa 7'nin siparişi görünüyor
    open('/kasa');

    // Ne zaman: kasiyer karttaki bağlantıya basar
    await userEvent.click(await screen.findByRole('link', { name: 'Adisyonu aç' }));

    // O zaman
    expect(await screen.findByRole('heading', { name: /Masa 7 · Adisyon/ })).toBeInTheDocument();
  });

  it('H4 AC3 · Giriş yapmamış kullanıcı adisyonu göremez', async () => {
    // Verilen: oturum yok
    sessionStorage.clear();

    // Ne zaman: adisyon adresi açılır
    open();

    // O zaman: giriş sayfası açılır
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});
