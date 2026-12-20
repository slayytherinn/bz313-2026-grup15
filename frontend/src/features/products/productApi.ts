import { apiRequest } from '../../shared/api/client';
import type { IngredientRef } from '../../shared/contract';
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

/** ProductEndpoints.AdminProductDto: pasif malzemeler de yöneticiye döner. */
export interface ProductResponse extends AdminProduct {
  bundleItems: { productId: number; name: LocalizedText; quantity: number }[];
  ingredients: (IngredientRef & { isRemovable: boolean; isActive: boolean })[];
}

/** ProductRequest · PUT'ta atlanan opsiyonel alanlar sunucuda varsayılanlarına döner. */
export type ProductInput = Pick<AdminProduct, 'categoryId' | 'name' | 'price'> &
  Partial<Pick<AdminProduct, 'description' | 'isFeatured' | 'allergens'>> & {
    isBundle?: boolean;
    bundleItems?: Pick<ProductResponse['bundleItems'][number], 'productId' | 'quantity'>[];
  };

function productBody(input: ProductInput) {
  const { name, price } = validateProduct(input);
  const { categoryId, description, isFeatured, allergens, isBundle, bundleItems } = input;
  return {
    categoryId, name, description, price, isFeatured, allergens, isBundle,
    bundleItems: bundleItems?.map(({ productId, quantity }) => ({ productId, quantity })),
  };
}

export function setSoldOut(id: number, isSoldOut: boolean) {
  return apiRequest<ProductResponse>(`/products/${id}/sold-out`, { method: 'PATCH', body: { isSoldOut } });
}
export function setOnMenu(id: number, isOnMenu: boolean) {
  return apiRequest<ProductResponse>(`/products/${id}/menu`, { method: 'PATCH', body: { isOnMenu } });
}

// B5.4 · Yönetici listesinde menü dışındaki ürünler de bulunur.
export function getProducts(signal?: AbortSignal) {
  return apiRequest<ProductResponse[]>('/products', { signal });
}

export async function createProduct(input: ProductInput) {
  return apiRequest<ProductResponse>('/products', { method: 'POST', body: productBody(input) });
}

export async function updateProduct(id: number, input: ProductInput) {
  return apiRequest<ProductResponse>(`/products/${id}`, { method: 'PUT', body: productBody(input) });
}
