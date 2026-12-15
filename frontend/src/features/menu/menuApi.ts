import { apiRequest } from '../../shared/api/client';

export interface LocalizedText {
  tr: string;
  en?: string;
  zh?: string;
}

export interface MenuProduct {
  id: number;
  name: LocalizedText;
  description: LocalizedText;
  price: number;
  imageUrl: string | null;
  isAvailable: boolean;
  isFeatured: boolean;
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