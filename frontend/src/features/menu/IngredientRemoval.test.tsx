import { act, fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';
import type { MenuProduct } from './menuApi';
import { addToCart } from './cartUtils';

const product: MenuProduct = {
  id: 301, name: { tr: 'Mantı' }, description: { tr: '' }, price: 180, imageUrl: null,
  isAvailable: true, isFeatured: false, isBundle: false, bundleItems: [],
  ingredients: [
    { id: 1, name: { tr: 'Yoğurt' }, isRemovable: true },
    { id: 2, name: { tr: 'Hamur' }, isRemovable: false },
    { id: 3, name: { tr: 'Nane' }, isRemovable: true },
  ],
};
const endpoint = '/api/public/orders';
const submit = () => fireEvent.click(screen.getByText('Siparişi Gönder'));
const add = () => fireEvent.click(screen.getAllByLabelText('Mercimek Çorbası – Sepete Ekle')[0]);
const lemon = () => screen.getAllByLabelText('Limon')[0];
const open = () => render(
  <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
    <Routes><Route path="/masa/:qrKey" element={<MenuPage />} /></Routes>
  </MemoryRouter>
);

afterEach(async () => {
  sessionStorage.clear();
  await changeLanguage('tr');
});

it('B5.1 · yalnız çıkarılabilir malzemeler seçilir, paketlerde seçim yoktur', async () => {
  // Verilen
  const bundle = { ...product, id: 501, isBundle: true };
  server.use(http.get('/api/public/menu', () => HttpResponse.json({
    categories: [{ id: 1, name: { tr: 'Menü' }, sortOrder: 1, products: [product, bundle] }],
  })));
  // Ne zaman
  open();
  // O zaman
  const cards = await screen.findAllByRole('article');
  expect(within(cards[0]).getAllByRole('checkbox')).toHaveLength(2);
  expect(screen.queryByLabelText('Hamur')).toBeNull();
  expect(within(cards[1]).queryByRole('checkbox')).toBeNull();
});

it.each([[false, 2], [false, 99], [true, 1]] as const)(
  'B4-M30 / B5.1 · geçersiz seçim sepete girmez (paket %s, malzeme %i)', (isBundle, id) => {
    // Verilen
    const selected = { ...product, isBundle };
    // Ne zaman
    const cart = addToCart([], selected, [id]);
    // O zaman
    expect(cart).toEqual([]);
  }
);

it('B5.1 · aynı seçimler tek satırda birleşir ve yinelenen kimlikler ayıklanır', () => {
  // Verilen
  const cart = addToCart([], product, [3, 1, 3]);
  // Ne zaman
  const result = addToCart(cart, product, [1, 3]);
  // O zaman
  expect(result).toEqual([{ product, removedIngredientIds: [1, 3], quantity: 2 }]);
});

it('H2 AC1 · özelleştirilmiş satırın kontrolleri normal ürünü değiştirmez', async () => {
  // Verilen
  open();
  const cart = within(await screen.findByRole('region', { name: 'Sepetim' }));
  fireEvent.click(lemon());
  add();
  add();
  // Ne zaman
  const action = (label: string) => fireEvent.click(cart.getByLabelText('Mercimek Çorbası · Çıkarılacaklar: Limon – ' + label));
  action('Artır');
  expect(cart.getByText('270,00 TL')).toBeVisible();
  action('Azalt');
  action('Kaldır');
  // O zaman
  expect(cart.getByLabelText('Mercimek Çorbası – Artır')).toBeEnabled();
  expect(cart.queryByText('Çıkarılacaklar: Limon')).toBeNull();
  expect(cart.getByText('1')).toBeVisible();
});

it('H2 AC2 · tekrar gönderimde anahtar ve satırların malzeme seçimleri korunur', async () => {
  // Verilen
  const requests: { key: string | null; body: unknown }[] = [];
  server.use(http.post(endpoint, async ({ request }) => {
    requests.push({ key: request.headers.get('Idempotency-Key'), body: await request.clone().json() });
    if (requests.length === 1) return HttpResponse.error();
  }));
  open();
  await screen.findByText('Sepetim');
  fireEvent.click(lemon());
  add();
  add();
  // Ne zaman
  submit();
  await screen.findByRole('alert');
  expect(lemon()).toBeDisabled();
  submit();
  // O zaman
  await screen.findByText('Onay bekleniyor');
  expect(requests[0].key).toBeTruthy();
  expect(requests[0].body).toMatchObject({ items: [
    { productId: 101, quantity: 1, removedIngredientIds: [1001] },
    { productId: 101, quantity: 1, removedIngredientIds: [] },
  ] });
  expect(requests).toEqual([requests[0], requests[0]]);
});

it('H2 AC4 · 401 sonrasında aynı masanın malzeme seçimleri geri yüklenir', async () => {
  // Verilen
  server.use(http.post(endpoint, () => HttpResponse.json({ code: 'TABLE_SESSION_REQUIRED' }, { status: 401 })));
  const view = open();
  await screen.findByText('Sepetim');
  fireEvent.click(lemon());
  add();
  // Ne zaman
  submit();
  await screen.findByRole('alert');
  view.unmount();
  open();
  // O zaman
  expect(await screen.findByText('Çıkarılacaklar: Limon')).toBeVisible();
});

it('B5.1 · artık çıkarılamayan malzemenin bulunduğu taslak normal ürüne dönüşmez', async () => {
  // Verilen
  sessionStorage.setItem('kroren.orderDraft.' + TABLE_7_QR_KEY, JSON.stringify({
    items: [{ productId: 101, quantity: 1, removedIngredientIds: [9999] }],
  }));
  // Ne zaman
  open();
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Malzeme seçenekleri değişen');
  expect(screen.getByText('Sepetiniz boş.')).toBeVisible();
});

it.each([['en', 'Without: Lemon'], ['zh', '不要：柠檬']] as const)(
  'B5.1 · sepet malzemeleri seçilen dilde görünür (%s)', async (lang, expected) => {
    // Verilen
    open();
    await screen.findByText('Sepetim');
    fireEvent.click(lemon());
    add();
    // Ne zaman
    await act(() => changeLanguage(lang));
    // O zaman
    expect(screen.getByText(expected)).toBeVisible();
  }
);
