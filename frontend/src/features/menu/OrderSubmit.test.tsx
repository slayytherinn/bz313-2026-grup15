import { useState } from 'react';
import { Cart } from './Cart';
import { render, screen, fireEvent, within } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';

const endpoint = '/api/public/orders';
const submit = () => fireEvent.click(screen.getByRole('button', { name: 'Siparişi Gönder' }));
const note = () => screen.getByLabelText('Sipariş notu');
const addSoup = () => fireEvent.click(screen.getAllByLabelText('Mercimek Çorbası – Sepete Ekle')[0]);

async function renderMenu() {
  const view = render(
    <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
      <Routes>
        <Route path="/masa/:qrKey" element={<MenuPage />} />
      </Routes>
    </MemoryRouter>
  );
  const cart = within(await screen.findByRole('region', { name: 'Sepetim' }));
  return { cart, unmount: view.unmount };
}

describe('Sipariş gönderme (H2)', () => {
  it('H2 AC2 · sonradan tükenen ürün aynı anahtarla tekrar gönderilir ve 409 sepeti açar', async () => {
    // Verilen
    const keys: (string | null)[] = [];
    server.use(http.post(endpoint, ({ request }) => {
      keys.push(request.headers.get('Idempotency-Key'));
      return keys.length === 1 ? HttpResponse.error()
        : HttpResponse.json({ code: 'PRODUCT_UNAVAILABLE' }, { status: 409 });
    }));
    function Basket({ available }: { available: boolean }) {
      const [locked, setLocked] = useState(false);
      const product = {
        id: 201, name: { tr: 'Ayran' }, description: { tr: '' }, price: 35, imageUrl: null,
        isAvailable: available, isFeatured: false, isBundle: false, bundleItems: [],
      };
      return <Cart cart={[{ product, quantity: 1 }]} setCart={vi.fn()} locked={locked}
        setLocked={setLocked} initialNote="" onSessionExpired={vi.fn()} />;
    }
    const view = render(<Basket available />);
    submit();
    expect(await screen.findByRole('alert')).toHaveTextContent('Bağlantı hatası');
    expect(note()).toBeDisabled();
    // Ne zaman
    view.rerender(<Basket available={false} />);
    submit();
    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Sepetinizde satılamayan ürün var.');
    expect(keys[0]).toBeTruthy();
    expect(keys).toEqual([keys[0], keys[0]]);
    expect(note()).toBeEnabled();
    expect(screen.getByLabelText('Ayran – Kaldır')).toBeEnabled();
  });

  beforeEach(() => changeLanguage('tr'));
  afterEach(() => {
    sessionStorage.clear();
    vi.restoreAllMocks();
  });

  it('H2 AC2 · Masa 7 siparişi notuyla gönderilir ve onay bekler', async () => {
    // Verilen
    let body: unknown;
    server.use(http.post(endpoint, async ({ request }) => {
      body = await request.clone().json();
    }));
    await renderMenu();
    addSoup();
    addSoup();
    fireEvent.click(screen.getByLabelText('Ayran – Sepete Ekle'));
    fireEvent.change(note(), { target: { value: ' Sıcak olsun ' } });
    expect(screen.getByText('215,00 TL')).toBeInTheDocument();
    // Ne zaman
    submit();
    // O zaman
    const status = await screen.findByRole('status');
    expect(status).toHaveTextContent('Onay bekleniyor');
    expect(status).toHaveTextContent('215,00 TL');
    expect(status).toHaveTextContent(/#\d{4}/);
    expect(body).toEqual({
      items: [
        { productId: 101, quantity: 2, removedIngredientIds: [] },
        { productId: 201, quantity: 1, removedIngredientIds: [] },
      ],
      customerNote: 'Sıcak olsun',
    });
  });

  it('H2 AC2 · Başarılı gönderim sepeti ve notu temizler', async () => {
    // Verilen
    await renderMenu();
    addSoup();
    fireEvent.change(note(), { target: { value: 'Sıcak' } });
    // Ne zaman
    submit();
    // O zaman
    expect(await screen.findByText('Sepetiniz boş.')).toBeInTheDocument();
    expect(note()).toHaveValue('');
  });

  it('H2 AC4 · Yalnızca masa oturumuyla sipariş verilir, onay yetkisi sunulmaz', async () => {
    // Verilen
    let token: string | null = null;
    server.use(http.post(endpoint, ({ request }) => {
      token = request.headers.get('Authorization');
    }));
    await renderMenu();
    addSoup();
    // Ne zaman
    submit();
    // O zaman
    await screen.findByRole('status');
    expect(token).toBe('Bearer mock-table-token-7');
    expect(screen.queryByRole('button', { name: /onayla/i })).not.toBeInTheDocument();
  });

  it('H2 AC3 · Boş sepet için istek gönderilmez', async () => {
    // Verilen
    const post = vi.spyOn(globalThis, 'fetch');
    await renderMenu();
    post.mockClear();
    // Ne zaman
    submit();
    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Sepetiniz boş. Lütfen ürün ekleyin.');
    expect(post).not.toHaveBeenCalled();
  });

  it('H2 AC2 · Çift tıklama tek sipariş oluşturur', async () => {
    // Verilen
    let count = 0;
    server.use(http.post(endpoint, () => { count++; }));
    await renderMenu();
    addSoup();
    const button = screen.getByRole('button', { name: 'Siparişi Gönder' });
    // Ne zaman
    fireEvent.click(button);
    fireEvent.click(button);
    // O zaman
    expect(button).toBeDisabled();
    await screen.findByRole('status');
    expect(count).toBe(1);
  });

  it('H2 AC2 · Bağlantı hatasında aynı sipariş aynı anahtarla tekrar gönderilir', async () => {
    // Verilen
    const keys: (string | null)[] = [];
    server.use(http.post(endpoint, ({ request }) => {
      keys.push(request.headers.get('Idempotency-Key'));
      if (keys.length === 1) return HttpResponse.error();
    }));
    await renderMenu();
    addSoup();
    submit();
    expect(await screen.findByRole('alert')).toHaveTextContent('Bağlantı hatası');
    expect(note()).toBeDisabled();
    // Ne zaman
    submit();
    // O zaman
    await screen.findByText('Onay bekleniyor');
    expect(keys[0]).toBeTruthy();
    expect(keys).toEqual([keys[0], keys[0]]);
  });

  it('H2 AC2 · Yeni sipariş yeni anahtar alır', async () => {
    // Verilen
    const keys: (string | null)[] = [];
    server.use(http.post(endpoint, ({ request }) => {
      keys.push(request.headers.get('Idempotency-Key'));
    }));
    await renderMenu();
    addSoup();
    submit();
    await screen.findByRole('status');
    // Ne zaman
    addSoup();
    submit();
    // O zaman
    await screen.findByRole('status');
    expect(keys[1]).toBeTruthy();
    expect(keys[1]).not.toBe(keys[0]);
  });

  it('H2 AC2 · Yeni istek başarısızsa önceki başarı mesajı gösterilmez', async () => {
    // Verilen
    await renderMenu();
    addSoup();
    submit();
    await screen.findByRole('status');
    server.use(http.post(endpoint, () =>
      HttpResponse.json({ code: 'VALIDATION_FAILED' }, { status: 400 })
    ));
    // Ne zaman
    addSoup();
    submit();
    // O zaman
    await screen.findByRole('alert');
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it.each([
    ['AC3', 'EMPTY_CART', 400, 'Sepetiniz boş. Lütfen ürün ekleyin.'],
    ['AC2', 'VALIDATION_FAILED', 400, 'Sipariş bilgilerini kontrol edin.'],
    ['AC2', 'PRODUCT_UNAVAILABLE', 409, 'Sepetinizde satılamayan ürün var.'],
    ['AC2', 'INGREDIENT_NOT_REMOVABLE', 409, 'Seçilen malzeme çıkarılamaz.'],
    ['AC2', 'BUSINESS_DAY_CLOSED', 409, 'Restoran şu anda sipariş almıyor.'],
  ] as const)('H2 %s · %s hatasında sepet düzenlenebilir', async (_, code, status, message) => {
    // Verilen
    server.use(http.post(endpoint, () => HttpResponse.json({ code }, { status })));
    const { cart } = await renderMenu();
    addSoup();
    fireEvent.change(note(), { target: { value: 'Sıcak' } });
    // Ne zaman
    submit();
    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(cart.getByText('Mercimek Çorbası')).toBeInTheDocument();
    expect(note()).toHaveValue('Sıcak');
    expect(note()).toBeEnabled();
  });

  it('H2 AC4 · 401 sonrası aynı masa yeniden açılınca sepet geri gelir', async () => {
    // Verilen
    server.use(http.post(endpoint, () =>
      HttpResponse.json({ code: 'TABLE_SESSION_REQUIRED' }, { status: 401 })
    ));
    const { unmount } = await renderMenu();
    addSoup();
    fireEvent.change(note(), { target: { value: 'Sıcak' } });
    // Ne zaman
    submit();
    expect(await screen.findByRole('alert')).toHaveTextContent('Masa oturumunuz sona erdi.');
    unmount();
    const { cart } = await renderMenu();
    // O zaman
    expect(cart.getByText('Mercimek Çorbası')).toBeInTheDocument();
    expect(note()).toHaveValue('Sıcak');
  });
});
