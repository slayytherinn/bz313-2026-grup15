import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { setTokenProvider } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { getProducts, updateProduct } from './productApi';
import { readBundle } from './BundleFields';
import { ProductList } from './ProductList';

beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(async () => {
  setTokenProvider(() => null);
  await changeLanguage('tr');
});
const click = async (name: string) => fireEvent.click(await screen.findByRole('button', { name }));
const fill = (name: string, value: string) => fireEvent.change(screen.getByLabelText(name), { target: { value } });

it('H18 B4-M28 · paket kendi fiyatı ve miktarlarıyla kaydedilir', async () => {
  // Verilen
  render(<ProductList />);
  await click('Ürün ekle');
  fireEvent.click(screen.getByLabelText('Paket menü'));
  fill('Ürün adı (TR)', 'İkili');
  fill('Fiyat (TL)', '110');
  fill('Mercimek Çorbası', '1');
  fill('Ayran', '2');
  // Ne zaman
  await click('Kaydet');
  // O zaman
  expect(await screen.findByText('110,00 TL')).toBeVisible();
  await click('İkili ürününü düzenle');
  expect(screen.getByLabelText('Ayran')).toHaveValue('2');
});

it('H18 B4-M30 · başka paket bileşen olarak seçilemez', async () => {
  // Verilen
  render(<ProductList />);
  await click('Ürün ekle');
  // Ne zaman
  fireEvent.click(screen.getByLabelText('Paket menü'));
  // O zaman
  expect(screen.getByLabelText('Ayran')).toBeVisible();
  expect(screen.queryByLabelText('Döner + Ayran Menü')).not.toBeInTheDocument();
});

it('H18 B4-M30 · paket bileşenlerinin miktarı düzenlenir', async () => {
  // Verilen
  render(<ProductList />);
  await click('Döner + Ayran Menü ürününü düzenle');
  fill('Ayran', '3');
  // Ne zaman
  await click('Kaydet');
  await screen.findByText('Ürün kaydedildi.');
  // O zaman
  await click('Döner + Ayran Menü ürününü düzenle');
  expect(screen.getByLabelText('Ayran')).toHaveValue('3');
});

it('H18 B4-M28 · kampanya kategorisini sabit kimlik kullanmadan seçer', async () => {
  // Verilen
  server.use(http.get('/api/categories', () => HttpResponse.json([
    { id: 42, name: { tr: 'Kampanyalı Menüler' }, sortOrder: 0 },
    { id: 1, name: { tr: 'Çorbalar' }, sortOrder: 1 },
  ])));
  render(<ProductList />);
  await click('Ürün ekle');
  fill('Kategori', '1');
  // Ne zaman
  fireEvent.click(screen.getByLabelText('Paket menü'));
  // O zaman
  expect(screen.getByLabelText('Kategori')).toHaveValue('42');
  expect(screen.getByLabelText('Kategori')).toBeDisabled();
});

it('H18 B4-M28 · kampanya kategorisi yoksa başka kategoriye kaydetmez', async () => {
  // Verilen
  server.use(http.get('/api/categories', () => HttpResponse.json([
    { id: 1, name: { tr: 'Çorbalar' }, sortOrder: 1 },
  ])));
  render(<ProductList />);
  await click('Döner + Ayran Menü ürününü düzenle');
  // Ne zaman
  await click('Kaydet');
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Kampanyalı Menüler');
  expect(screen.getByLabelText('Ayran')).toHaveValue('1');
});

it('H18 B4-M30 · boş bırakılan bileşen çıkar, yeni bileşen eklenir', async () => {
  // Verilen
  render(<ProductList />);
  await click('Döner + Ayran Menü ürününü düzenle');
  fill('Ayran', '');
  fill('Mercimek Çorbası', '2');
  // Ne zaman
  await click('Kaydet');
  await screen.findByText('Ürün kaydedildi.');
  // O zaman
  const bundle = (await getProducts()).find(p => p.id === 501);
  expect(bundle?.bundleItems).toMatchObject([{ productId: 101, quantity: 2 }, { productId: 302, quantity: 1 }]);
});

it('H18 B4-M30 · başka paketteki ürün pakete dönüştürülemez', async () => {
  // Verilen
  const input = { name: { tr: 'İkili' }, categoryId: 5, price: 100, isBundle: true,
    bundleItems: [{ productId: 101, quantity: 1 }, { productId: 301, quantity: 1 }] };
  // Ne zaman
  const result = updateProduct(201, input);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 400, code: 'VALIDATION_FAILED' });
});

it.each([['EN', 'Bundle', 'Lentil Soup'], ['中文', '套餐', '扁豆汤']])(
  'H18 B4-M28 · %s diline geçildiğinde bileşen adedi korunur', async (language, title, soup) => {
    // Verilen
    render(<ProductList />);
    await click('Ürün ekle');
    fireEvent.click(screen.getByLabelText('Paket menü'));
    fill('Mercimek Çorbası', '2');
    // Ne zaman
    await click(language);
    // O zaman
    expect(await screen.findByRole('group', { name: title })).toBeVisible();
    expect(screen.getByLabelText(soup)).toHaveValue('2');
  },
);

it.each([[1, '1', false], [2, '1', true], [10, '10', true], [11, '1', false],
  [2, '0', false], [2, '11', false], [2, '1.5', false]] as const)(
  'H18 B1.3 · %i ürün ve %s adet sınırı', (count, quantity, valid) => {
    // Verilen
    const products = Array.from({ length: count }, (_, id) => ({ id, categoryId: 1, name: { tr: 'A' }, price: 1 }));
    const data = new FormData();
    products.forEach(p => data.set('qty-' + p.id, quantity));
    // Ne zaman
    const result = readBundle(data, products);
    // O zaman
    expect(!!result).toBe(valid);
  },
);

it('H18 B5.4 · yetki kaybında paket kaydedilemez', async () => {
  // Verilen
  render(<ProductList />);
  await click('Döner + Ayran Menü ürününü düzenle');
  setTokenProvider(() => 'mock-token-2');
  // Ne zaman
  await click('Kaydet');
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('yetkiniz yok');
});
