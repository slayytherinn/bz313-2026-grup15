import { fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, it } from 'vitest';
import { AppRoutes } from '../../app/AppRoutes';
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

afterEach(clearSession);
function login(role: StaffRole) {
  const person = staff.find(p => p.role === role);
  if (!person) throw new Error(role);
  saveSession({ accessToken: 'mock-token-' + person.id, user: { ...person, role },
    expiresAt: new Date(Date.now() + 600000).toISOString() });
}

function open() {
  render(<MemoryRouter initialEntries={['/yonetim/urunler']}><AppRoutes /></MemoryRouter>);
}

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
