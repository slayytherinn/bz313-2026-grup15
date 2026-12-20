import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it } from 'vitest';
import { AppRoutes } from '../../app/AppRoutes';
import { changeLanguage } from '../../shared/i18n/setup';
import { server } from '../../mocks/server';
import { clearSession, saveSession } from '../auth/session';
import { staff } from '../../mocks/data';
import { resetProducts } from '../../mocks/handlers/products';
import { StaffRole } from '../../shared/contract';

it('B5.4 · ürünsüz kategori filtrelenebilir', async () => {
  // Verilen
  login('Manager');
  server.use(http.get('/api/categories', () => HttpResponse.json([{ id: 12, name: { tr: 'Salatalar' }, sortOrder: 1 }])));
  open();
  // Ne zaman
  fireEvent.click(await screen.findByRole('button', { name: /Salatalar/ }));
  // O zaman
  expect(screen.getByText('Henüz ürün yok.')).toBeVisible();
});

afterEach(async () => {
  clearSession();
  await changeLanguage('tr');
});
function login(role: StaffRole) {
  const person = staff.find(p => p.role === role);
  if (!person) throw new Error(role);
  saveSession({ accessToken: 'mock-token-' + person.id, user: { ...person, role },
    expiresAt: new Date(Date.now() + 600000).toISOString() });
}

function open() {
  render(<MemoryRouter initialEntries={['/yonetim/urunler']}><AppRoutes /></MemoryRouter>);
}

it.each([
  ['tr', 'Yönetim', 'Kategoriler', 'Ürünler'],
  ['en', 'Management', 'Categories', 'Products'],
  ['zh', '管理', '分类', '产品'],
] as const)('B5.4 · yönetim ana sayfasından ürünlere geçilir (%s)', async (lang, home, categories, products) => {
  // Verilen
  login('Manager');
  await changeLanguage(lang);
  render(<MemoryRouter initialEntries={['/yonetim']}><AppRoutes /></MemoryRouter>);
  expect(await screen.findByRole('heading', { name: home })).toBeVisible();
  expect(screen.getByRole('link', { name: categories })).toHaveAttribute('href', '/yonetim/kategoriler');
  const link = screen.getByRole('link', { name: products });
  expect(link).toHaveAttribute('href', '/yonetim/urunler');
  // Ne zaman
  fireEvent.click(link);
  // O zaman
  expect(await screen.findByRole('heading', { name: products })).toBeVisible();
});

it('B5.4 · yan menüde ürünler bağlantısı ürün ekranında seçilidir', async () => {
  // Verilen
  login('Manager');
  // Ne zaman
  open();
  // O zaman
  const link = await screen.findByRole('link', { name: 'Ürünler' });
  expect(link).toHaveAttribute('href', '/yonetim/urunler');
  expect(link).toHaveAttribute('aria-current', 'page');
  expect(screen.getByRole('link', { name: 'Kategoriler' })).not.toHaveAttribute('aria-current');
});

it('B5.4 · ürünlerden yönetim ana sayfasına dönülür', async () => {
  // Verilen
  login('Manager');
  open();
  // Ne zaman
  fireEvent.click(await screen.findByRole('link', { name: '← Yönetim' }));
  // O zaman
  expect(await screen.findByRole('heading', { name: 'Yönetim' })).toBeVisible();
  expect(screen.queryByRole('heading', { name: 'Ürünler' })).not.toBeInTheDocument();
});

it('B5.4 · yönetici ürünleri ve kategori adlarını görür', async () => {
  // Verilen
  login('Manager');
  // Ne zaman
  open();
  // O zaman
  expect(await screen.findByText('Mercimek Çorbası')).toBeVisible();
  expect(screen.getByRole('button', { name: /Çorbalar/ })).toBeVisible();
});

it.each(['Cashier', 'Waiter', 'Printer'] as const)('B5.4 · %s ürün ekranına erişemez', async role => {
  // Verilen
  login(role);
  // Ne zaman
  open();
  // O zaman
  expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeVisible();
  expect(screen.queryByText('Ürün ekle')).not.toBeInTheDocument();
});

it('B5.4 · oturumsuz erişim giriş ekranına yönlendirilir', async () => {
  // Verilen
  clearSession();
  // Ne zaman
  open();
  // O zaman
  expect(await screen.findByRole('textbox')).toBeVisible();
  expect(screen.queryByText('Ürün ekle')).not.toBeInTheDocument();
});

it('B5.4 · ürün yokken de API kategorileri seçilebilir', async () => {
  // Verilen
  login('Manager');
  resetProducts([]);
  server.use(http.get('/api/categories', () => HttpResponse.json([{ id: 12, name: { tr: 'Salatalar' }, sortOrder: 1 }])));
  // Ne zaman
  open();
  fireEvent.click(await screen.findByText('Ürün ekle'));
  // O zaman
  expect(screen.getByRole('option', { name: 'Salatalar' })).toHaveValue('12');
});

it('B4-M31 · fiyat düzenleme öne çıkarma ve alerjenleri korur', async () => {
  // Verilen
  login('Manager');
  open();
  const edit = () => screen.findByRole('button', { name: /Mercimek Çorbası ürününü düzenle/ });
  fireEvent.click(await edit());
  fireEvent.change(screen.getByLabelText(/Alerjenler/), { target: { value: 'süt, soya' } });
  // Ne zaman
  fireEvent.click(screen.getByText('Kaydet'));
  await screen.findByText('Ürün kaydedildi.');
  fireEvent.click(await edit());
  // O zaman
  expect(screen.getByLabelText('Öne çıkar')).toBeChecked();
  expect(screen.getByLabelText(/Alerjenler/)).toHaveValue('süt, soya');
});
