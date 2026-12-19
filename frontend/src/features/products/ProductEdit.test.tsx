import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { setTokenProvider } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { getProducts } from './productApi';
import { resetProducts } from '../../mocks/handlers/products';
import { ProductList } from './ProductList';

const manager = () => 'mock-token-1';
beforeEach(() => setTokenProvider(manager));
afterEach(async () => {
  vi.restoreAllMocks();
  setTokenProvider(() => null);
  await changeLanguage('tr');
});

const field = (label: string) => screen.getByLabelText(label);
const fill = (label: string, value: string) => fireEvent.change(field(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }));
const price = 'Fiyat (TL)';

async function editSoup() {
  render(<ProductList />);
  fireEvent.click(await screen.findByRole('button', { name: 'Mercimek Çorbası ürününü düzenle' }));
}

it('H8 AC1 · yalnız fiyat değiştiğinde paket ve diğer ürün bilgileri korunur', async () => {
  // Verilen
  const products = await getProducts();
  const bundle = products.find(p => p.id === 501);
  if (!bundle) throw new Error('Paket bulunamadı');
  const original = { ...bundle, description: { tr: 'Menü', en: 'Meal', zh: '套餐' },
    isFeatured: true, allergens: ['süt', 'gluten, buğday'] };
  resetProducts(products.map(p => p.id === original.id ? original : p));
  render(<ProductList />);
  fireEvent.click(await screen.findByRole('button', { name: /Döner \+ Ayran Menü ürününü düzenle/ }));
  fill(price, '210');
  // Ne zaman
  save();
  await screen.findByText('Ürün kaydedildi.');
  // O zaman
  expect((await getProducts()).find(p => p.id === original.id)).toEqual({ ...original, price: 210 });
});

it('B5.4 · seçilen ürünün mevcut değerlerini getirir', async () => {
  // Verilen
  render(<ProductList />);
  // Ne zaman
  fireEvent.click(await screen.findByRole('button', { name: /Mercimek Çorbası ürününü düzenle/ }));
  // O zaman
  expect(field('Ürün adı (TR)')).toHaveValue('Mercimek Çorbası');
  expect(field('Ürün adı (EN)')).toHaveValue('Lentil Soup');
  expect(field('Ürün adı (ZH)')).toHaveValue('扁豆汤');
  expect(field('Açıklama (TR)')).toHaveValue('Limon ile servis edilir.');
  expect(field('Kategori')).toHaveValue('1');
  expect(field(price)).toHaveValue('90');
});

it('B5.4 · ad, açıklama ve kategori liste yenilendikten sonra korunur', async () => {
  // Verilen
  await editSoup();
  fill('Ürün adı (TR)', 'Süzme Mercimek');
  fill('Açıklama (ZH)', '热汤');
  fill('Kategori', '2');
  // Ne zaman
  save();
  fireEvent.click(await screen.findByRole('button', { name: /Süzme Mercimek ürününü düzenle/ }));
  // O zaman
  expect(field('Açıklama (ZH)')).toHaveValue('热汤');
  expect(field('Kategori')).toHaveValue('2');
  expect(field('Ürün adı (EN)')).toHaveValue('Lentil Soup');
});

it('H8 AC1 · yönetici listesinde fiyat değişir, mevcut sipariş satırı 180 TL kalır', async () => {
  // Verilen
  await editSoup();
  const soup = () => pendingOrder.items.find(item => item.productId === 101);
  expect(soup()).toMatchObject({ quantity: 2, unitPrice: 90, lineTotal: 180 });
  // Ne zaman
  fill(price, '100');
  save();
  // O zaman
  expect(await screen.findByText('100,00 TL')).toBeVisible();
  expect(screen.queryByText('90,00 TL')).not.toBeInTheDocument();
  expect(soup()).toMatchObject({ unitPrice: 90, lineTotal: 180 });
});

it.each(['-50', '', '0'])('H8 AC2 · "%s" fiyatını kaydetmez', async value => {
  // Verilen
  await editSoup();
  fill(price, value);
  const request = vi.spyOn(globalThis, 'fetch');
  // Ne zaman
  save();
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent("Fiyat 0'dan büyük bir sayı olmalı");
  expect(request).not.toHaveBeenCalled();
});

it('H8 AC3 · kasiyer tokenı ile gönderilen fiyat değişikliği reddedilir', async () => {
  // Verilen
  await editSoup();
  fill(price, '100');
  setTokenProvider(() => 'mock-token-2');
  // Ne zaman
  save();
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Ürün düzenleme yetkiniz yok.');
  expect(field(price)).toHaveValue('100');
});

it('B5.4 · iptal istek göndermeden değişiklikleri bırakır', async () => {
  // Verilen
  await editSoup();
  fill(price, '100');
  const request = vi.spyOn(globalThis, 'fetch');
  // Ne zaman
  fireEvent.click(screen.getByRole('button', { name: 'İptal' }));
  // O zaman
  expect(request).not.toHaveBeenCalled();
  expect(screen.queryByRole('form')).not.toBeInTheDocument();
  expect(screen.getByText('90,00 TL')).toBeVisible();
});

it('B5.4 · çift gönderim yalnız bir PUT oluşturur', async () => {
  // Verilen
  await editSoup();
  const request = vi.spyOn(globalThis, 'fetch');
  const form = screen.getByRole('form');
  // Ne zaman
  fireEvent.submit(form);
  fireEvent.submit(form);
  // O zaman
  await screen.findByText('Ürün kaydedildi.');
  expect(request.mock.calls.filter(([, options]) => options?.method === 'PUT')).toHaveLength(1);
});

it.each([
  [400, 'Ürün bilgilerini kontrol edin.'],
  [401, 'Oturumunuz sona erdi.'],
  [404, 'Ürün bulunamadı.'],
  [500, 'Ürün kaydedilemedi.'],
  [0, 'Bağlantı kesildi.'],
] as const)('B5.4 · güncelleme hatasında (%i) form verilerini korur', async (status, message) => {
  // Verilen
  server.use(http.put('/api/products/101', () => status ? new HttpResponse(null, { status }) : HttpResponse.error()));
  await editSoup();
  fill(price, '99,50');
  fill('Açıklama (EN)', 'With lemon');
  // Ne zaman
  save();
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent(message);
  expect(field(price)).toHaveValue('99,50');
  expect(field('Açıklama (EN)')).toHaveValue('With lemon');
  expect(screen.getByRole('button', { name: 'Kaydet' })).toBeEnabled();
});
