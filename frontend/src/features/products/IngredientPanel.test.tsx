import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { setTokenProvider } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { ProductList } from './ProductList';

beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(async () => {
  setTokenProvider(() => null);
  await changeLanguage('tr');
});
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
  fireEvent.change(screen.getByLabelText('Malzeme (TR)'), { target: { value: 'Taze limon' } });
  setTokenProvider(() => 'mock-token-2');
  // Ne zaman
  click('Kaydet');
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Ürün düzenleme yetkiniz yok.');
  expect(screen.getByLabelText('Malzeme (TR)')).toHaveValue('Taze limon');
});

it.each([
  ['tr', 'Aktif', 'Yeni malzeme'],
  ['en', 'Active', 'New ingredient'],
  ['zh', '启用', '新配料'],
] as const)('B5.4 · %s aktiflik yalnızca düzenlemede görünür', async (lang, active, add) => {
  // Verilen
  render(<ProductList />);
  await open();
  expect(screen.queryByLabelText('Aktif')).not.toBeInTheDocument();
  // Ne zaman
  click('Limon');
  await changeLanguage(lang);
  // O zaman
  expect(await screen.findByLabelText(active)).toBeChecked();
  click(add);
  expect(screen.queryByLabelText(active)).not.toBeInTheDocument();
});

it('B5.4 · oluşturma isteği aktiflik göndermeden üç dilde adı kaydeder', async () => {
  // Verilen
  let body: unknown;
  server.use(http.post('/api/products/101/ingredients', async ({ request }) => {
    body = await request.clone().json();
  }));
  render(<ProductList />);
  await open();
  // Ne zaman
  const name = { tr: 'Nane', en: 'Mint', zh: '薄荷' };
  for (const [lang, value] of Object.entries(name)) {
    fireEvent.change(screen.getByLabelText(`Malzeme (${lang.toUpperCase()})`), { target: { value } });
  }
  click('Kaydet');
  // O zaman
  await screen.findByText('Ürün kaydedildi.');
  expect(body).toEqual({ name, isRemovable: false });
  await open();
  click('Nane');
  expect(screen.getByLabelText('Aktif')).toBeChecked();
});

it.each([
  ['Aktif', { isActive: false }],
  ['Çıkarılabilir', { isRemovable: false }],
  ['Malzeme (EN)', { name: { tr: 'Limon', en: 'Fresh lemon', zh: '柠檬' } }],
] as const)('B5.4 · %s değişince PUT yalnız değişen alanı gönderir', async (label, expected) => {
  // Verilen
  let body: unknown;
  server.use(http.put('/api/ingredients/1001', async ({ request }) => {
    body = await request.clone().json();
  }));
  render(<ProductList />);
  await open();
  click('Limon');
  // Ne zaman
  const field = screen.getByLabelText(label);
  if ('name' in expected) fireEvent.change(field, { target: { value: expected.name.en } });
  else fireEvent.click(field);
  click('Kaydet');
  // O zaman
  await screen.findByText('Ürün kaydedildi.');
  expect(body).toEqual(expected);
});

it('B5.4 · değişiklik yoksa boş PUT gönderilmez', async () => {
  // Verilen
  let calls = 0;
  server.use(http.put('/api/ingredients/1001', () => {
    calls++;
    return HttpResponse.error();
  }));
  render(<ProductList />);
  await open();
  click('Limon');
  // Ne zaman
  click('Kaydet');
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Kaydedilecek değişiklik yok.');
  expect(calls).toBe(0);
});
