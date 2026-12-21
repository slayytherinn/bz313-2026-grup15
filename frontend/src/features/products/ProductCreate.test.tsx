import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { server } from '../../mocks/server';
import { setTokenProvider } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { ProductList } from './ProductList';

beforeEach(() => {
  setTokenProvider(() => 'mock-token-1');
});
afterEach(async () => {
  vi.restoreAllMocks();
  setTokenProvider(() => null);
  await changeLanguage('tr');
});

const endpoint = '/api/products';
const button = (name: string) => screen.getByRole('button', { name });
const fill = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

async function openForm() {
  render(<ProductList />);
  fireEvent.click(await screen.findByRole('button', { name: 'Ürün ekle' }));
  fill('Ürün adı (TR)', 'Çay');
  fill('Fiyat (TL)', '15,75');
  fireEvent.change(screen.getByRole('combobox'), { target: { value: '3' } });
}

it('B5.4 · kayıt sonrasında yeni ürün ve fiyatı listede görünür', async () => {
  // Verilen
  await openForm();
  // Ne zaman
  fireEvent.click(button('Kaydet'));
  // O zaman
  expect(await screen.findByText('Çay')).toBeVisible();
  expect(screen.getByText('15,75 TL')).toBeVisible();
  expect(screen.queryByRole('form')).not.toBeInTheDocument();
});

it('B1 · dil değiştiğinde çok dilli alanlar korunur ve doğru gönderilir', async () => {
  // Verilen
  const received = vi.fn();
  server.use(http.post(endpoint, async ({ request }) => {
    received(await request.json());
    return new HttpResponse(null, { status: 204 });
  }));
  await openForm();
  fill('Ürün adı (EN)', 'Tea');
  fill('Açıklama (TR)', 'Sıcak');
  // Ne zaman
  fireEvent.click(button('EN'));
  fill('Description (EN)', 'Hot');
  fireEvent.click(button('中文'));
  fill('产品名称 (ZH)', '茶');
  fill('描述 (ZH)', '热');
  fireEvent.click(button('保存'));
  // O zaman
  await screen.findByText('产品已保存。');
  expect(received).toHaveBeenCalledWith({
    name: { tr: 'Çay', en: 'Tea', zh: '茶' }, description: { tr: 'Sıcak', en: 'Hot', zh: '热' },
    isBundle: false, isFeatured: false, allergens: [],
    price: 15.75, categoryId: 3,
  });
});

it.each([
  ['Ürün adı (TR)', '  ', 'Türkçe ürün adı'],
  ['Fiyat (TL)', '0', 'Fiyat'],
  ['Fiyat (TL)', '1.005', 'Fiyat'],
  ['Fiyat (TL)', '', 'Fiyat'],
  ['Kategori', '', 'Kategori seçin'],
])('B1.3 · geçersiz %s (%s) kaydedilmez', async (label, value, message) => {
  // Verilen
  await openForm();
  fill(label, value);
  const request = vi.spyOn(globalThis, 'fetch');
  // Ne zaman
  fireEvent.click(button('Kaydet'));
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent(message);
  expect(request).not.toHaveBeenCalled();
});

it('B5.4 · iptal istek göndermeden formu kapatır', async () => {
  // Verilen
  await openForm();
  const request = vi.spyOn(globalThis, 'fetch');
  // Ne zaman
  fireEvent.click(button('İptal'));
  // O zaman
  expect(screen.queryByRole('form')).not.toBeInTheDocument();
  expect(request).not.toHaveBeenCalled();
});

it('B5.4 · çift gönderimde yalnız bir POST yapılır', async () => {
  // Verilen
  await openForm();
  const form = screen.getByRole('form');
  const request = vi.spyOn(globalThis, 'fetch');
  // Ne zaman
  fireEvent.submit(form);
  fireEvent.submit(form);
  // O zaman
  await screen.findByText('Çay');
  expect(request.mock.calls.filter(([, options]) => options?.method === 'POST')).toHaveLength(1);
});

it.each([
  [400, 'Ürün bilgilerini kontrol edin.'],
  [401, 'Oturumunuz sona erdi.'],
  [403, 'Ürün ekleme yetkiniz yok.'],
  [0, 'Bağlantı kesildi.'],
] as const)('B5.4 · kayıt hatasında (%i) form korunur', async (status, message) => {
  // Verilen
  server.use(http.post(endpoint, () => status ? new HttpResponse(null, { status }) : HttpResponse.error()));
  await openForm();
  // Ne zaman
  fireEvent.click(button('Kaydet'));
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent(message);
  expect(screen.getByLabelText('Ürün adı (TR)')).toHaveValue('Çay');
  expect(screen.getByLabelText('Fiyat (TL)')).toHaveValue('15,75');
  expect(screen.getByRole('combobox')).toHaveValue('3');
  expect(button('Kaydet')).toBeEnabled();
});
