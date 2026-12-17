import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { setTokenProvider } from '../../shared/api/client';
import { ProductList } from './ProductList';

beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(() => setTokenProvider(() => null));
const open = async () => fireEvent.click(await screen.findByRole('button', { name: 'Malzemeler · Mercimek Çorbası' }));
const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }));

it('B5.4 · yeni malzeme kayıttan sonra seçilebilir', async () => {
  // Verilen
  render(<ProductList />);
  await open();
  // Ne zaman
  fireEvent.change(screen.getByLabelText('Malzeme (TR)'), { target: { value: 'Nane' } });
  click('Kaydet');
  // O zaman
  await screen.findByText('Ürün kaydedildi.');
  await open();
  expect(screen.getByRole('button', { name: 'Nane' })).toBeVisible();
});

it('B3-Ingredient · pasif ve çıkarılamaz malzeme yeniden düzenlenebilir', async () => {
  // Verilen
  render(<ProductList />);
  await open();
  click('Limon');
  // Ne zaman
  fireEvent.click(screen.getByLabelText('Aktif'));
  fireEvent.click(screen.getByLabelText('Çıkarılabilir'));
  click('Kaydet');
  // O zaman
  await screen.findByText('Ürün kaydedildi.');
  await open();
  click('Limon · Pasif');
  expect(screen.getByLabelText('Aktif')).not.toBeChecked();
  expect(screen.getByLabelText('Çıkarılabilir')).not.toBeChecked();
});

it('B1 · Türkçe ad girilmeden malzeme eklenemez', async () => {
  // Verilen
  render(<ProductList />);
  await open();
  // Ne zaman
  click('Kaydet');
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Türkçe malzeme adını girin.');
});

it('B5.4 · yetki kaybında malzeme formu korunur', async () => {
  // Verilen
  render(<ProductList />);
  await open();
  click('Limon');
  setTokenProvider(() => 'mock-token-2');
  // Ne zaman
  click('Kaydet');
  // O zaman
  await screen.findByRole('alert');
  expect(screen.getByLabelText('Malzeme (TR)')).toHaveValue('Limon');
});
