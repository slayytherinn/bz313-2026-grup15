import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { server } from '../../mocks/server';
import { setTokenProvider } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { ProductList } from './ProductList';

beforeEach(() => {
  setTokenProvider(() => 'mock-token-1');
});
afterEach(async () => {
  setTokenProvider(() => null);
  await changeLanguage('tr');
});

const row = { id: 1, categoryId: 2, name: { tr: 'Çay' }, price: 25, isSoldOut: false, isOnMenu: true, isBundle: false };

it('B5.4 · yanıt gelene kadar yüklenme durumunu gösterir', async () => {
  // Verilen
  const page = <ProductList />;
  // Ne zaman
  render(page);
  // O zaman
  expect(screen.getByRole('status')).toHaveTextContent('Ürünler yükleniyor');
  await screen.findByRole('list');
});

it('B5.4 · yönetici listesini TL fiyatlarıyla gösterir', async () => {
  // Verilen
  const page = <ProductList />;
  // Ne zaman
  render(page);
  // O zaman
  expect(await screen.findByText('Mercimek Çorbası')).toBeVisible();
  expect(screen.getByText('90,00 TL')).toBeVisible();
  expect(screen.getAllByRole('listitem')).toHaveLength(6);
});

it('B5.4 · kategori seçilince yalnız o kategorinin ürünlerini gösterir', async () => {
  // Verilen
  render(<ProductList />);
  // Ne zaman
  fireEvent.click(await screen.findByRole('button', { name: /Kategori #3/ }));
  // O zaman
  expect(screen.getByText('Ayran')).toBeVisible();
  expect(screen.getAllByRole('listitem')).toHaveLength(1);
});

it.each([
  [{ isOnMenu: false }, 'Menü dışında'],
  [{ isSoldOut: true }, 'Tükendi'],
  [{}, 'Satışta'],
])('B4-M8 · %j için %s durumunu gösterir', async (fields, status) => {
  // Verilen
  server.use(http.get('/api/products', () => HttpResponse.json([{ ...row, ...fields }])));
  // Ne zaman
  render(<ProductList />);
  // O zaman
  expect(await screen.findByText(status)).toBeVisible();
  expect(screen.getByText('Çay')).toBeVisible();
});

it('B5.4 · boş listeyi hata olarak göstermez', async () => {
  // Verilen
  server.use(http.get('/api/products', () => HttpResponse.json([])));
  // Ne zaman
  render(<ProductList />);
  // O zaman
  expect(await screen.findByText('Henüz ürün yok.')).toBeVisible();
});

it('B4-M8 · tükenen bileşen paketin satışını engeller', async () => {
  // Verilen
  const bundleItems = [{ productId: 1, quantity: 1 }, { productId: 2, quantity: 1 }];
  const bundle = { ...row, id: 3, isBundle: true, bundleItems };
  server.use(http.get('/api/products', () => HttpResponse.json([row, { ...row, id: 2, isSoldOut: true }, bundle])));
  // Ne zaman
  render(<ProductList />);
  // O zaman
  expect(await screen.findByText('Satışa kapalı')).toBeVisible();
});

it.each([
  {}, [null], [row, row], [{ ...row, price: '25' }], [{ ...row, name: { tr: 'Çay', en: 3 } }],
  [{ ...row, isBundle: true, bundleItems: [{ productId: 2, quantity: 0 }, { productId: 3, quantity: 1 }] }],
  [{ ...row, isBundle: true, bundleItems: [{ productId: 2, quantity: 1 }, { productId: 2, quantity: 1 }] }],
].map(data => ({ data })))(
  'B5.4 · bozuk yanıtta hata gösterir (%j)', async ({ data }) => {
    // Verilen
    server.use(http.get('/api/products', () => HttpResponse.json(data)));
    // Ne zaman
    render(<ProductList />);
    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Ürünler yüklenemedi');
  },
);

it('B5.4 · API hatasından sonra listeyi yeniden yükler', async () => {
  // Verilen
  server.use(http.get('/api/products', () => new HttpResponse(null, { status: 500 }), { once: true }));
  render(<ProductList />);
  // Ne zaman
  fireEvent.click(await screen.findByRole('button', { name: 'Tekrar dene' }));
  // O zaman
  expect(await screen.findByText('Ayran')).toBeVisible();
});

it.each([['EN', 'Lentil Soup'], ['中文', '扁豆汤']])('B1 · %s seçilince ürün adını çevirir', async (name, text) => {
  // Verilen
  render(<ProductList />);
  await screen.findByText('Mercimek Çorbası');
  // Ne zaman
  fireEvent.click(screen.getByRole('button', { name }));
  // O zaman
  expect(await screen.findByText(text)).toBeVisible();
  expect(screen.getByText('Mantı')).toBeVisible();
});
