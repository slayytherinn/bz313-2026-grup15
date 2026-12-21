import { Blob as NodeBlob, File as NodeFile } from 'node:buffer';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { setTokenProvider } from '../../shared/api/client';
import { getProducts } from './productApi';
import './ProductList';
import { ProductImage } from './ProductImage';
import { uploadImage, validImage } from './imageApi';

beforeEach(() => {
  setTokenProvider(() => 'mock-token-1');
});
async function testFile() {
  // jsdom File ile Node fetch farklı Blob uygulamaları kullanıyor.
  const native = await new Response(new URLSearchParams()).formData();
  vi.stubGlobal('File', NodeFile);
  vi.stubGlobal('Blob', NodeBlob);
  vi.stubGlobal('FormData', native.constructor);
  return new File(['abc'], 'tea.png', { type: 'image/png' });
}
afterEach(() => {
  vi.unstubAllGlobals();
  setTokenProvider(() => null);
});

it('B1.3 · file alanı olmayan görsel isteği reddedilir', async () => {
  // Verilen
  const body = new FormData();
  body.append('other', 'invalid');
  // Ne zaman
  const result = await fetch('/api/products/201/image', {
    method: 'POST', headers: { Authorization: 'Bearer mock-token-1' }, body,
  });
  // O zaman
  expect(result.status).toBe(400);
});

it('B5.4 · multipart file alanıyla yüklenen görsel ürün listesine yansır', async () => {
  // Verilen
  const id = 201;
  const file = await testFile();
  // Ne zaman
  const imageUrl = await uploadImage(id, file);
  // O zaman
  expect(imageUrl).toContain('data:image/png;base64,');
  expect(await getProducts()).toContainEqual(expect.objectContaining({ id, imageUrl }));
});

it.each([['image/jpeg', 2097152, true], ['image/png', 2097153, false], ['image/gif', 1, false],
  ['image/png', 0, false]] as const)('B1.3 · %s (%i bayt)', (type, size, expected) => {
  // Verilen
  const data = new Blob([new ArrayBuffer(size)], { type });
  // Ne zaman
  const result = validImage(data);
  // O zaman
  expect(result).toBe(expected);
});

it.each([[null, 201, 401], ['mock-token-2', 201, 403], ['mock-token-1', 9999, 404]] as const)(
  'B5.4 · yükleme (%s, %i) %i döner', async (token, id, status) => {
    // Verilen
    setTokenProvider(() => token);
    const file = await testFile();
    // Ne zaman
    const result = uploadImage(id, file);
    // O zaman
    await expect(result).rejects.toMatchObject({ status });
  },
);

it('B5.4 · görsel önizlemesi yükleme hatasında korunur', async () => {
  // Verilen
  server.use(http.post('/api/products/9999/image', () => new HttpResponse(null, { status: 500 })));
  render(<ProductImage name="Çay" id={9999} imageUrl={null} disabled={false} refresh={() => {}} />);
  const image = new File(['abc'], 'tea.png', { type: 'image/png' });
  fireEvent.change(screen.getByLabelText('Görsel · Çay'), { target: { files: [image] } });
  await waitFor(() => expect(screen.getByRole('button', { name: 'Yükle' })).toBeEnabled());
  // Ne zaman
  fireEvent.click(screen.getByRole('button', { name: 'Yükle' }));
  // O zaman
  await screen.findByRole('alert');
  expect(screen.getByRole('img')).toHaveAttribute('src', 'data:image/png;base64,YWJj');
});
