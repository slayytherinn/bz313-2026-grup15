import type { Order } from '../../shared/contract';
import { addToCart, decreaseQuantity, removeFromCart, cartTotal } from './cartUtils';
import type { MenuProduct } from './menuApi';
import { sendOrder } from './orderApi';
import { newIdempotencyKey, setTokenProvider } from '../../shared/api/client';

const product: MenuProduct = {
  id: 101,
  name: { tr: 'Mercimek Çorbası' },
  description: { tr: '' },
  price: 90,
  imageUrl: null,
  isAvailable: true,
  isFeatured: true,
  isBundle: false,
  bundleItems: [],
};

function distinctItems(count: number) {
  return Array.from({ length: count }, (_, index) => ({
    product: { ...product, id: index + 1 },
    quantity: 1,
  }));
}

describe('Sepet işlemleri (H2)', () => {
  it('H2 AC1 · Aynı ürün tekrar eklenince tek satırda adedi artar', () => {
    // Verilen
    const cart = addToCart([], product);
    // Ne zaman
    const result = addToCart(cart, product);
    // O zaman
    expect(result).toEqual([{ product, quantity: 2 }]);
  });

  it('H2 AC1 · Toplam tutar her satırın fiyatı ve adediyle hesaplanır', () => {
    // Verilen
    const cart = [
      { product, quantity: 2 },
      { product: { ...product, id: 201, price: 35 }, quantity: 1 },
    ];
    // Ne zaman
    const total = cartTotal(cart);
    // O zaman
    expect(total).toBe(215);
  });

  it('H2 AC1 · Ürün adedi bir azaltılır', () => {
    // Verilen
    const cart = [{ product, quantity: 2 }];
    // Ne zaman
    const result = decreaseQuantity(cart, product.id);
    // O zaman
    expect(result).toEqual([{ product, quantity: 1 }]);
    expect(cartTotal(result)).toBe(90);
  });

  it('H2 AC1 · Seçilen ürün tüm adediyle sepetten çıkarılır', () => {
    // Verilen
    const [other] = distinctItems(1);
    const cart = [other, { product, quantity: 2 }];
    // Ne zaman
    const result = removeFromCart(cart, product.id);
    // O zaman
    expect(result).toEqual([other]);
  });

  it('H2 AC1 · Adedi sıfıra inen satır sepetten kaldırılır', () => {
    // Verilen
    const [other] = distinctItems(1);
    const cart = [other, { product, quantity: 1 }];
    // Ne zaman
    const result = decreaseQuantity(cart, product.id);
    // O zaman
    expect(result).toEqual([other]);
  });

  it('H2 AC1 · Tükenen ürün eklenemez', () => {
    // Verilen
    const soldOut = { ...product, isAvailable: false };
    // Ne zaman
    const result = addToCart([], soldOut);
    // O zaman
    expect(result).toEqual([]);
  });

  it('H2 AC1 · Ürün adedi 20 ile sınırlıdır', () => {
    // Verilen
    let cart = addToCart([], product);
    // Ne zaman
    for (let i = 0; i < 25; i++) {
      cart = addToCart(cart, product);
    }
    // O zaman
    expect(cart).toEqual([{ product, quantity: 20 }]);
  });

  it('H2 AC1 · Sepete 30. farklı ürün eklenebilir', () => {
    // Verilen
    const cart = distinctItems(29);
    // Ne zaman
    const result = addToCart(cart, product);
    // O zaman
    expect(result).toEqual([...distinctItems(29), { product, quantity: 1 }]);
  });

  it('H2 AC1 · 31. farklı ürün eklenemez', () => {
    // Verilen
    const cart = distinctItems(30);
    // Ne zaman
    const result = addToCart(cart, product);
    // O zaman
    expect(result).toEqual(distinctItems(30));
  });
});

describe('Sipariş API (H2)', () => {
  beforeEach(() => {
    setTokenProvider(() => 'mock-table-token-7');
  });

  afterEach(() => {
    setTokenProvider(() => null);
  });

  const body = {
    items: [
      { productId: 101, quantity: 2, removedIngredientIds: [] },
      { productId: 201, quantity: 1, removedIngredientIds: [] },
    ],
    customerNote: '',
  };

  it('H2 AC2 · Masa 7 için onay bekleyen siparişin tamamı döner', async () => {
    // Verilen
    const request = {
      items: [{ ...body.items[0], removedIngredientIds: [1001] }, body.items[1]],
      customerNote: 'Çorbalar sıcak olsun.',
    };
    // Ne zaman
    const order = await sendOrder(request, newIdempotencyKey());
    // O zaman
    expect(order).toEqual({
      id: expect.any(Number),
      tableNo: 7,
      billId: 310,
      status: 'PendingApproval',
      createdAt: new Date(order.createdAt).toISOString(),
      decidedAt: null,
      decidedBy: null,
      rejectReason: null,
      cancelledAt: null,
      cancelledBy: null,
      customerNote: 'Çorbalar sıcak olsun.',
      printStatus: null,
      items: [
        {
          id: expect.any(Number),
          productId: 101,
          productName: { tr: 'Mercimek Çorbası', en: 'Lentil Soup', zh: '扁豆汤' },
          billId: 310,
          unitPrice: 90,
          quantity: 2,
          lineTotal: 180,
          isCancelled: false,
          removedIngredients: [
            { id: 1001, name: { tr: 'Limon', en: 'Lemon', zh: '柠檬' } },
          ],
        },
        {
          id: expect.any(Number),
          productId: 201,
          productName: { tr: 'Ayran', en: 'Ayran', zh: '酸奶饮料' },
          billId: 310,
          unitPrice: 35,
          quantity: 1,
          lineTotal: 35,
          isCancelled: false,
          removedIngredients: [],
        },
      ],
      total: 215,
    } satisfies Order);
    expect(order.items[0].id).not.toBe(order.items[1].id);
  });

  it('H2 AC2 · Aynı anahtarla gönderilen sipariş tekrar oluşturulmaz', async () => {
    // Verilen
    const key = newIdempotencyKey();
    const order = await sendOrder(body, key);
    // Ne zaman
    const repeated = await sendOrder(body, key);
    // O zaman
    expect(repeated).toEqual(order);
  });

  it('H2 AC3 · Boş sipariş reddedilir', async () => {
    // Verilen
    const empty = { ...body, items: [] };
    // Ne zaman
    const result = sendOrder(empty, newIdempotencyKey());
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 400, code: 'EMPTY_CART' });
  });

  it('H2 AC4 · Masa oturumu olmadan sipariş reddedilir', async () => {
    // Verilen
    setTokenProvider(() => null);
    // Ne zaman
    const result = sendOrder(body, newIdempotencyKey());
    // O zaman
    await expect(result).rejects.toMatchObject({
      status: 401,
      code: 'TABLE_SESSION_REQUIRED',
    });
  });

  it.each([
    { change: { quantity: 21 }, status: 400, code: 'VALIDATION_FAILED' },
    { change: { productId: 401 }, status: 409, code: 'PRODUCT_UNAVAILABLE' },
    { change: { removedIngredientIds: [999] }, status: 409, code: 'INGREDIENT_NOT_REMOVABLE' },
  ])('H2 AC2 · Sipariş gönderiminde $code hatası iletilir', async ({ change, status, code }) => {
    // Verilen
    const request = { ...body, items: [{ ...body.items[0], ...change }] };
    // Ne zaman
    const result = sendOrder(request, newIdempotencyKey());
    // O zaman
    await expect(result).rejects.toMatchObject({ status, code });
  });
});
