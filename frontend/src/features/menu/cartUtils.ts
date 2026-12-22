import type { MenuProduct } from './menuApi';

export interface CartItem {
  product: MenuProduct;
  quantity: number;
  removedIngredientIds?: number[];
}

export function removableIngredients(product: MenuProduct) {
  return product.isBundle ? [] : product.ingredients?.filter(i => i.isRemovable === true) ?? [];
}

export function validRemoval(product: MenuProduct, ids: number[] = []) {
  const options = removableIngredients(product);
  return Array.isArray(ids) && ids.every(id => options.some(i => i.id === id));
}

const normalize = (ids: number[]) => [...new Set(ids)].sort((a, b) => a - b);

export function lineKey(productId: number, ids: number[] = []) {
  return productId + ':' + normalize(ids).join(',');
}

export function cartKey(item: CartItem) {
  return lineKey(item.product.id, item.removedIngredientIds);
}

export function addToCart(
  cart: CartItem[],
  product: MenuProduct,
  removed: number[] = []
): CartItem[] {
  if (!product.isAvailable || !validRemoval(product, removed)) return cart;

  const key = lineKey(product.id, removed);
  const existing = cart.find(item => cartKey(item) === key);

  if (existing) {
    return cart.map((item) =>
      item === existing
        ? {
            ...item,
            quantity: Math.min(item.quantity + 1, 20),
          }
        : item
    );
  }

  if (cart.length >= 30) return cart;

  const item: CartItem = { product, quantity: 1 };
  if (removed.length) item.removedIngredientIds = normalize(removed);
  return [...cart, item];
}

export function decreaseQuantity(
  cart: CartItem[],
  productId: number,
  ids?: number[]
): CartItem[] {
  return cart
    .map((item) =>
      cartKey(item) === lineKey(productId, ids)
        ? { ...item, quantity: item.quantity - 1 }
        : item
    )
    .filter((item) => item.quantity > 0);
}

export function removeFromCart(
  cart: CartItem[],
  productId: number,
  ids?: number[]
): CartItem[] {
  return cart.filter(
    (item) => cartKey(item) !== lineKey(productId, ids)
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
