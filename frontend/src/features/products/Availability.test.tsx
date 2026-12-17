import { act, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it } from 'vitest';
import { setTokenProvider } from '../../shared/api/client';
import { HubEvents } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { MenuContent } from '../menu/MenuContent';
import { setSoldOut } from './productApi';
import { ProductList } from './ProductList';

const manager = () => setTokenProvider(() => 'mock-token-1');
const table = () => setTokenProvider(() => 'mock-table-token-7');
afterEach(() => setTokenProvider(() => null));
const notify = () => act(() => fakeHub.current.emit(HubEvents.ProductAvailabilityChanged, {
  productId: 201, isAvailable: false,
}));

it('B7 · yönetici ekranı olaydan sonra paket durumunu da günceller', async () => {
  // Verilen
  manager();
  render(<ProductList />);
  await screen.findByText('Ayran');
  await setSoldOut(201, true);
  // Ne zaman
  notify();
  // O zaman
  expect(await screen.findByText('Satışa kapalı')).toBeVisible();
  expect(screen.getByRole('button', { name: 'Tükendi işaretini kaldır · Ayran' })).toBeEnabled();
});

it('B7.2 · bağlantı dönünce güncel ürünler alınır', async () => {
  // Verilen
  manager();
  render(<ProductList />);
  await screen.findByText('Ayran');
  fakeHub.current.drop();
  await setSoldOut(201, true);
  // Ne zaman
  act(() => fakeHub.current.comeBack());
  // O zaman
  expect(await screen.findByText('Satışa kapalı')).toBeVisible();
});

it('B7 · açık ürün formu olayla silinmez', async () => {
  // Verilen
  manager();
  render(<ProductList />);
  fireEvent.click(await screen.findByRole('button', { name: 'Ayran ürününü düzenle' }));
  const price = screen.getByLabelText('Fiyat (TL)');
  fireEvent.change(price, { target: { value: '55' } });
  await setSoldOut(201, true);
  // Ne zaman
  notify();
  // O zaman
  expect(price).toHaveValue('55');
  fireEvent.click(screen.getByRole('button', { name: 'İptal' }));
  expect(await screen.findByText('Satışa kapalı')).toBeVisible();
});

it('B4-M8 · tükenen ürün sepette korunur ve adedi artırılamaz', async () => {
  // Verilen
  table();
  render(<MemoryRouter><MenuContent /></MemoryRouter>);
  fireEvent.click(await screen.findByRole('button', { name: 'Ayran – Sepete Ekle' }));
  manager();
  await setSoldOut(201, true);
  table();
  // Ne zaman
  notify();
  // O zaman
  expect(await screen.findByText('Sepetinizde satılamayan ürün var.')).toBeVisible();
  expect(screen.getByRole('button', { name: 'Ayran – Artır' })).toBeDisabled();
});
