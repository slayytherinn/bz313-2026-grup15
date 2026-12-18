import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { server } from '../../mocks/server';
import { apiRequest, setTokenProvider } from '../../shared/api/client';
import { getProducts, setOnMenu, setSoldOut } from './productApi';
import { ProductList } from './ProductList';

it('B4-M8 · H9 tükendi değişikliği menü görünürlüğünü etkilemez', async () => {
  // Verilen
  await setOnMenu(201, false);
  render(<ProductList />);
  // Ne zaman
  await click('Tükendi işaretle · Ayran');
  // O zaman
  await screen.findByRole('button', { name: 'Tükendi işaretini kaldır · Ayran' });
  expect(await getProducts()).toContainEqual(expect.objectContaining({ id: 201, isOnMenu: false, isSoldOut: true }));
});

it('B5.4 · H9 yönetici tükendi işaretini kaldırır', async () => {
  // Verilen
  render(<ProductList />);
  // Ne zaman
  await click('Tükendi işaretini kaldır · Künefe');
  // O zaman
  expect(await screen.findByRole('button', { name: 'Tükendi işaretle · Künefe' })).toBeVisible();
});

it.each([[null, 401], ['mock-token-2', 403], ['mock-token-3', 403]] as const)(
  'B5.4 · H9 yetkisiz istek (%s) %i', async (token, status) => {
    // Verilen
    setTokenProvider(() => token);
    // Ne zaman
    const result = setSoldOut(201, true);
    // O zaman
    await expect(result).rejects.toMatchObject({ status });
  },
);

it.each([[201, 400], [9999, 404]])('B5.4 · H9 geçersiz istek (%i) %i', async (id, status) => {
  // Verilen
  const body = { isSoldOut: 1 };
  // Ne zaman
  const result = apiRequest(`/products/${id}/sold-out`, { method: 'PATCH', body });
  // O zaman
  await expect(result).rejects.toMatchObject({ status });
});

beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(() => setTokenProvider(() => null));
const click = async (name: string) => fireEvent.click(await screen.findByRole('button', { name }));

it('B5.4 · menüden kaldırılan ürün silinmeden geri eklenir', async () => {
  // Verilen
  render(<ProductList />);
  // Ne zaman
  await click('Menüden kaldır · Ayran');
  // O zaman
  expect(await screen.findByText('Menü dışında')).toBeVisible();
  await click('Menüye ekle · Ayran');
  expect(await screen.findByRole('button', { name: 'Menüden kaldır · Ayran' })).toBeVisible();
});

it.each([[null, 401], ['mock-token-2', 403]] as const)('B5.4 · menü yetkisi (%s) %i', async (token, status) => {
  // Verilen
  setTokenProvider(() => token);
  // Ne zaman
  const result = setOnMenu(201, false);
  // O zaman
  await expect(result).rejects.toMatchObject({ status });
});

it('B5.4 · bulunmayan ürünün menü durumu değişmez', async () => {
  // Verilen
  const id = 9999;
  // Ne zaman
  const result = setOnMenu(id, false);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 404 });
});

it('B5.4 · metin biçimindeki menü işareti reddedilir', async () => {
  // Verilen
  const body = { isOnMenu: 'false' };
  // Ne zaman
  const result = apiRequest('/products/201/menu', { method: 'PATCH', body });
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 400 });
});

it.each([409, 500, 0])('B5.4 · menü hatasında (%i) tekrar denenebilir', async status => {
  // Verilen
  server.use(http.patch('/api/products/201/menu', () => status ? new HttpResponse(null, { status }) : HttpResponse.error()));
  render(<ProductList />);
  // Ne zaman
  await click('Menüden kaldır · Ayran');
  // O zaman
  await screen.findByRole('alert');
  expect(screen.getByRole('button', { name: 'Menüden kaldır · Ayran' })).toBeEnabled();
});
