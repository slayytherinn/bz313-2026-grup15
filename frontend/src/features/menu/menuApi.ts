import { apiRequest } from '../../shared/api/client';
import type { LocalizedText } from '../../shared/i18n/localized';

export interface MenuProduct {
  id: number;
  name: LocalizedText;
  description: LocalizedText;
  price: number;
  imageUrl: string | null;
  isAvailable: boolean;
  isFeatured: boolean;
  allergens?: string[];
  ingredients?: { id: number; name: LocalizedText; isRemovable: boolean }[];
  isBundle: boolean;
  bundleItems: {
    productId: number;
    name: LocalizedText;
    quantity: number;
  }[];
}

export interface MenuCategory {
  id: number;
  name: LocalizedText;
  sortOrder: number;
  products: MenuProduct[];
}

export interface MenuResponse {
  categories: MenuCategory[];
}

export function getMenu(signal?: AbortSignal) {
  return apiRequest<MenuResponse>('/public/menu', { signal });
}
