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

describe('Sepet işlemleri (H2)', () => {
  it('Ürün eklenir ve toplam güncellenir', () => {
    const cart = addToCart(addToCart([], product), product);
    expect(cart[0].quantity).toBe(2);
    expect(cartTotal(cart)).toBe(180);
    expect(cartTotal(decreaseQuantity(cart, 101))).toBe(90);
    expect(removeFromCart(cart, 101)).toEqual([]);
  });

  it('Tükenen ürün eklenemez', () => {
    expect(addToCart([], {
      ...product,
      isAvailable: false,
    })).toEqual([]);
  });

  it('Adet sınırı 20 olur', () => {
    let cart = addToCart([], product);
    for (let i = 0; i < 25; i++) {
      cart = addToCart(cart, product);
    }
    expect(cart[0].quantity).toBe(20);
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

  it('Sipariş gönderilir ve tekrar oluşturulmaz', async () => {
    const key = newIdempotencyKey();
    const order = await sendOrder(body, key);

    expect(order.total).toBe(215);
    expect(order.status).toBe('PendingApproval');
    expect(await sendOrder(body, key)).toEqual(order);
  });

  it('Boş sipariş reddedilir', async () => {
    await expect(sendOrder(
      { ...body, items: [] },
      newIdempotencyKey()
    )).rejects.toMatchObject({ status: 400, code: 'EMPTY_CART' });
  });

  it('Oturumsuz sipariş reddedilir', async () => {
    setTokenProvider(() => null);
    await expect(sendOrder(
      body,
      newIdempotencyKey()
    )).rejects.toMatchObject({ status: 401 });
  });
});