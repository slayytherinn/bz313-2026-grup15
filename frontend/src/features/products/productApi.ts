import { apiRequest } from '../../shared/api/client';
import type { LocalizedText } from '../../shared/i18n/localized';

/** Bölüm 3 · Yönetici ürün modeli. Müşteri menüsündeki isAvailable türetilmiş bir alandır. */
export interface AdminProduct {
  id: number;
  categoryId: number;
  name: LocalizedText;
  description: LocalizedText;
  price: number;
  isSoldOut: boolean;
  isBundle: boolean;
  imageUrl: string | null;
  isOnMenu: boolean;
  isFeatured: boolean;
  allergens: string[];
}

/** İstemcinin düzenlediği alanlar. Bölüm 5.4 tam POST/PUT şemasını belirtmiyor. */
export type ProductInput = Pick<AdminProduct, 'categoryId' | 'name' | 'price'> &
  Partial<Pick<AdminProduct, 'description' | 'isFeatured' | 'allergens'>> & {
    isBundle?: boolean;
    bundleItems?: { productId: number; quantity: number }[];
  };

function productBody(input: ProductInput) {
  const { categoryId, name, description, price, isFeatured, allergens, isBundle, bundleItems } = input;
  const tr = name.tr.trim();
  if (!tr || Object.values({ ...name, tr }).some(value => value && value.length > 100)) {
    throw new RangeError('name');
  }
  if (description && Object.values(description).some(value => value && value.length > 500)) {
    throw new RangeError('description');
  }
  if (!Number.isFinite(price) || price < 0.01 || price > 99999.99 || Number(price.toFixed(2)) !== price) {
    throw new RangeError('price');
  }
  return { categoryId, name: { ...name, tr }, description, price, isFeatured, allergens, isBundle, bundleItems };
}

// Bölüm 5.4 yanıt zarfını tanımlamıyor. Menü dışındaki ürünler dahil yanıtı aynen ilet.
export function getProducts(signal?: AbortSignal) {
  return apiRequest<unknown>('/products', { signal });
}

export async function createProduct(input: ProductInput) {
  return apiRequest<unknown>('/products', { method: 'POST', body: productBody(input) });
}

export async function updateProduct(id: number, input: ProductInput) {
  return apiRequest<unknown>(`/products/${id}`, { method: 'PUT', body: productBody(input) });
}
