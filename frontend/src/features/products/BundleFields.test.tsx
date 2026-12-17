import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { setTokenProvider } from '../../shared/api/client';
import { readBundle } from './BundleFields';
import { ProductList } from './ProductList';

beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(() => setTokenProvider(() => null));
const click = async (name: string) => fireEvent.click(await screen.findByRole('button', { name }));
const fill = (name: string, value: string) => fireEvent.change(screen.getByLabelText(name), { target: { value } });

it('H18 B4-M28 · paket kendi fiyatı ve miktarlarıyla kaydedilir', async () => {
  // Verilen
  render(<ProductList />);
  await click('Ürün ekle');
  fireEvent.click(screen.getByLabelText('Paket menü'));
  fill('Ürün adı (TR)', 'İkili');
  fill('Kategori', '5');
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

it('H18 B4-M30 · paket bileşenleri düzenlenir, başka paket seçilemez', async () => {
  // Verilen
  render(<ProductList />);
  await click('Döner + Ayran Menü ürününü düzenle');
  expect(screen.queryByLabelText('Döner + Ayran Menü')).not.toBeInTheDocument();
  fill('Ayran', '3');
  // Ne zaman
  await click('Kaydet');
  await screen.findByText('Ürün kaydedildi.');
  // O zaman
  await click('Döner + Ayran Menü ürününü düzenle');
  expect(screen.getByLabelText('Ayran')).toHaveValue('3');
});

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
