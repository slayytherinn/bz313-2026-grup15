import { apiRequest } from '../../shared/api/client';
import type { LocalizedText } from '../../shared/i18n/localized';
import { validateProduct } from './productValidation';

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
  const { name, price } = validateProduct(input);
  const { categoryId, description, isFeatured, allergens, isBundle, bundleItems } = input;
  return { categoryId, name, description, price, isFeatured, allergens, isBundle, bundleItems };
}

// Bölüm 5.4 yanıt zarfını tanımlamıyor. Menü dışındaki ürünler dahil yanıtı aynen ilet.
export function setSoldOut(id: number, isSoldOut: boolean) {
  return apiRequest<unknown>(`/products/${id}/sold-out`, { method: 'PATCH', body: { isSoldOut } });
}

export function setOnMenu(id: number, isOnMenu: boolean) {
  return apiRequest<unknown>(`/products/${id}/menu`, { method: 'PATCH', body: { isOnMenu } });
}

export function getProducts(signal?: AbortSignal) {
  return apiRequest<unknown>('/products', { signal });
}

export async function createProduct(input: ProductInput) {
  return apiRequest<unknown>('/products', { method: 'POST', body: productBody(input) });
}

export async function updateProduct(id: number, input: ProductInput) {
  return apiRequest<unknown>(`/products/${id}`, { method: 'PUT', body: productBody(input) });
}
