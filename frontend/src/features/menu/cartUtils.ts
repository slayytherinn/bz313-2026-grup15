import type { MenuProduct } from './menuApi';

export interface CartItem {
  product: MenuProduct;
  quantity: number;
}

export function addToCart(
  cart: CartItem[],
  product: MenuProduct
): CartItem[] {
  if (!product.isAvailable) return cart;

  const existing = cart.find(
    (item) => item.product.id === product.id
  );

  if (existing) {
    return cart.map((item) =>
      item.product.id === product.id
        ? {
            ...item,
            quantity: Math.min(item.quantity + 1, 20),
          }
        : item
    );
  }

  if (cart.length >= 30) return cart;

  return [...cart, { product, quantity: 1 }];
}

export function decreaseQuantity(
  cart: CartItem[],
  productId: number
): CartItem[] {
  return cart
    .map((item) =>
      item.product.id === productId
        ? { ...item, quantity: item.quantity - 1 }
        : item
    )
    .filter((item) => item.quantity > 0);
}

export function removeFromCart(
  cart: CartItem[],
  productId: number
): CartItem[] {
  return cart.filter(
    (item) => item.product.id !== productId
  );
}

// Tahmini sepet tutarı.
// Kesin sipariş tutarı sunucudan gelir.
export function cartTotal(cart: CartItem[]): number {
  return cart.reduce(
    (total, item) =>
      total +
      Math.round(item.product.price * 100) * item.quantity,
    0
  ) / 100;
}
