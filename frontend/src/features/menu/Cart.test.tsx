import { render, screen, fireEvent, within } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';

async function renderMenu() {
  render(
    <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
      <Routes>
        <Route path="/masa/:qrKey" element={<MenuPage />} />
      </Routes>
    </MemoryRouter>
  );
  return within(await screen.findByRole('region', { name: 'Sepetim' }));
}

const soup = 'Mercimek Çorbası';
const add = (name: string) => screen.getAllByLabelText(name + ' – Sepete Ekle')[0];
const click = (button: HTMLElement) => fireEvent.click(button);

describe('Sepet arayüzü (H2)', () => {
  beforeEach(() => changeLanguage('tr'));
  afterEach(() => sessionStorage.clear());

  it('H2 AC1 · Menüden eklenen ürün sepette bir adet görünür', async () => {
    // Verilen
    const cart = await renderMenu();
    // Ne zaman
    click(add(soup));
    // O zaman
    expect(cart.getByText(soup)).toBeInTheDocument();
    expect(cart.getByText('1')).toBeInTheDocument();
  });

  it('H2 AC1 · Artır düğmesi adedi ve satır tutarını günceller', async () => {
    // Verilen
    const cart = await renderMenu();
    click(add(soup));
    // Ne zaman
    click(cart.getByLabelText(soup + ' – Artır'));
    // O zaman
    expect(cart.getByText('2')).toBeInTheDocument();
    expect(cart.getAllByText('180,00 TL')).toHaveLength(2);
  });

  it('H2 AC1 · Tahmini toplam farklı ürünlerin tutarlarını içerir', async () => {
    // Verilen
    const cart = await renderMenu();
    click(add(soup));
    click(add(soup));
    // Ne zaman
    click(add('Ayran'));
    // O zaman
    expect(cart.getByText('Tahmini toplam').parentElement).toHaveTextContent('215,00 TL');
  });

  it('H2 AC1 · Azalt düğmesi adedi ve toplamı düşürür', async () => {
    // Verilen
    const cart = await renderMenu();
    click(add(soup));
    click(add(soup));
    // Ne zaman
    click(cart.getByLabelText(soup + ' – Azalt'));
    // O zaman
    expect(cart.getByText('1')).toBeInTheDocument();
    expect(cart.getAllByText('90,00 TL')).toHaveLength(2);
  });

  it.each(['Azalt', 'Kaldır'])('H2 AC1 · Son üründe %s sepeti boşaltır', async (action) => {
    // Verilen
    const cart = await renderMenu();
    click(add(soup));
    if (action === 'Kaldır') click(add(soup));
    // Ne zaman
    click(cart.getByLabelText(soup + ' – ' + action));
    // O zaman
    expect(cart.queryByText(soup)).not.toBeInTheDocument();
    expect(cart.getByText('Sepetiniz boş.')).toBeInTheDocument();
    expect(cart.getByText('0,00 TL')).toBeInTheDocument();
  });

  it('H2 AC1 · Tükenen ürün sepete eklenemez', async () => {
    // Verilen
    const cart = await renderMenu();
    // Ne zaman
    const button = add('Künefe');
    click(button);
    // O zaman
    expect(button).toBeDisabled();
    expect(cart.getByText('Sepetiniz boş.')).toBeInTheDocument();
  });

  it('H2 AC1 · 20 adette menü ve sepet artırma düğmeleri kapanır', async () => {
    // Verilen
    const cart = await renderMenu();
    const button = add('Ayran');
    for (let i = 0; i < 19; i++) click(button);
    // Ne zaman
    click(cart.getByLabelText('Ayran – Artır'));
    // O zaman
    expect(cart.getByText('20')).toBeInTheDocument();
    expect(button).toBeDisabled();
    expect(cart.getByLabelText('Ayran – Artır')).toBeDisabled();
  });

  it('H2 AC1 · 30 satırda yalnızca yeni ürün ekleme engellenir', async () => {
    // Verilen
    const products = Array.from({ length: 31 }, (_, id) => ({
      id: id + 1, name: { tr: 'Ürün ' + (id + 1) }, price: 1,
      description: { tr: '' }, isAvailable: true, isFeatured: false,
      imageUrl: null, isBundle: false, bundleItems: [],
    }));
    server.use(http.get('/api/public/menu', () => HttpResponse.json({
      categories: [{ id: 1, name: { tr: 'Menü' }, sortOrder: 1, products }],
    })));
    const cart = await renderMenu();
    const buttons = screen.getAllByText('Sepete Ekle');
    // Ne zaman
    buttons.slice(0, 30).forEach(click);
    click(buttons[30]);
    click(buttons[0]);
    // O zaman
    expect(cart.getByText('Ürün 30')).toBeInTheDocument();
    expect(buttons[30]).toBeDisabled();
    expect(cart.queryByText('Ürün 31')).not.toBeInTheDocument();
    expect(cart.getByText('2')).toBeInTheDocument();
  });
});
