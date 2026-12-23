import { render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { server } from '../../mocks/server';
import type { MenuProduct } from './menuApi';
import { MenuPage } from './MenuPage';

const corba: MenuProduct = {
  id: 101, name: { tr: 'Mercimek Çorbası' }, description: { tr: '' }, price: 90, imageUrl: null,
  isAvailable: true, isFeatured: false, isBundle: false, bundleItems: [],
};

/** Çorbalar'da bir ürün, Tatlılar'da verilen ürünler vardır. */
function menuWithDesserts(products: MenuProduct[]) {
  server.use(http.get('/api/public/menu', () => HttpResponse.json({
    categories: [
      { id: 1, name: { tr: 'Çorbalar' }, sortOrder: 1, products: [corba] },
      { id: 5, name: { tr: 'Tatlılar' }, sortOrder: 2, products },
    ],
  })));
}

async function openMenu() {
  render(
    <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
      <Routes><Route path="/masa/:qrKey" element={<MenuPage />} /></Routes>
    </MemoryRouter>,
  );
  await screen.findByRole('heading', { name: 'Çorbalar' });
}

describe('Müşteri menüsündeki kategoriler (H1)', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => sessionStorage.clear());

  it('H1 · Ürünü olmayan kategorinin başlığı görünmez', async () => {
    // Verilen: Tatlılar kategorisinde ürün yok
    menuWithDesserts([]);

    // Ne zaman: müşteri menüyü açar
    await openMenu();

    // O zaman
    expect(screen.queryByRole('heading', { name: 'Tatlılar' })).not.toBeInTheDocument();
  });

  it('H1 · Bütün ürünleri tükenen kategori görünmeye devam eder', async () => {
    // Verilen: Tatlılar'daki tek ürün Künefe tükendi
    menuWithDesserts([{ ...corba, id: 401, name: { tr: 'Künefe' }, isAvailable: false }]);

    // Ne zaman: müşteri menüyü açar
    await openMenu();

    // O zaman
    expect(screen.getByRole('heading', { name: 'Tatlılar' })).toBeInTheDocument();
  });
});
