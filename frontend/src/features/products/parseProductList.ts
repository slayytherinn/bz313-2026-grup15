import { isIngredient } from './ingredientApi';
import type { AdminProduct, ProductInput } from './productApi';
import { validateProduct } from './productValidation';

export type EditableProduct = Pick<AdminProduct, 'id' | 'categoryId' | 'name' | 'price'>
  & Partial<Pick<AdminProduct, 'description' | 'allergens' | 'isFeatured'>> & Pick<ProductInput, 'bundleItems'>;

function record(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

function localized(value: unknown): value is AdminProduct['name'] {
  return record(value) && typeof value.tr === 'string'
    && Object.values(value).every(part => typeof part === 'string');
}

function integer(value: unknown): value is number {
  return typeof value === 'number' && Number.isInteger(value) && value >= -2147483648 && value <= 2147483647;
}

function parseRow(value: unknown) {
  if (!record(value)) throw new Error('product');
  const { id, categoryId, name, price, isSoldOut, isOnMenu, isBundle, bundleItems } = value;
  if (!integer(id) || !integer(categoryId) || !localized(name)
    || typeof isSoldOut !== 'boolean' || typeof isOnMenu !== 'boolean' || typeof isBundle !== 'boolean') {
    throw new Error('product');
  }
  const { description } = value;
  if (description !== undefined && !localized(description)) throw new Error('description');
  const fields = validateProduct({ name, description, price });
  const imageUrl = typeof value.imageUrl === 'string' ? value.imageUrl : null;
  const ingredients: unknown = value.ingredients;
  if (ingredients !== undefined && (!Array.isArray(ingredients) || !ingredients.every(isIngredient))) {
    throw new Error('ingredients');
  }
  const { isFeatured, allergens } = value;
  if (isFeatured !== undefined && typeof isFeatured !== 'boolean') throw new Error('isFeatured');
  if (allergens !== undefined && (!Array.isArray(allergens) || !allergens.every(a => typeof a === 'string'))) {
    throw new Error('allergens');
  }
  const row = { id, categoryId, ...fields, description, isSoldOut, isOnMenu, imageUrl, ingredients, allergens, isFeatured };
  if (!isBundle) return { ...row, parts: [], bundleItems: undefined };
  if (!Array.isArray(bundleItems) || bundleItems.length < 2 || bundleItems.length > 10) throw new Error('bundleItems');
  const items = bundleItems.map((item: unknown) => {
    if (!record(item) || !integer(item.productId) || !integer(item.quantity)
      || item.quantity < 1 || item.quantity > 10) throw new Error('bundleItems');
    return { productId: item.productId, quantity: item.quantity };
  });
  const parts = items.map(item => item.productId);
  if (new Set(parts).size !== parts.length) throw new Error('bundleItems');
  return { ...row, parts, bundleItems: items };
}

// B5.4 · Geçici mock dizi döndürüyor. Tanınmayan yanıt boş liste sayılmaz.
export function parseProductList(response: unknown) {
  if (!Array.isArray(response)) throw new Error('products');
  const rows = response.map(parseRow);
  const byId = new Map(rows.map(row => [row.id, row]));
  if (byId.size !== rows.length) throw new Error('id');
  return rows.map(row => ({
    ...row,
    unavailable: row.parts.some(id => {
      const part = byId.get(id);
      return !part?.isOnMenu || part.isSoldOut || part.parts.length > 0;
    }),
  }));
}
