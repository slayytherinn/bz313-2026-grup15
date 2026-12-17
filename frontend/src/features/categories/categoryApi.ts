import { apiRequest } from '../../shared/api/client';
import type { LocalizedText } from '../../shared/i18n/localized';

export interface CategoryInput {
  name: LocalizedText;
  sortOrder: number;
}

export interface Category extends CategoryInput {
  id: number;
}

export async function getCategories(signal?: AbortSignal) {
  const categories = await apiRequest<Category[]>('/categories', { signal });
  return categories.sort((a, b) => a.sortOrder - b.sortOrder);
}

export function createCategory({ name, sortOrder }: CategoryInput) {
  return apiRequest<Category | void>('/categories', {
    method: 'POST',
    body: { name, sortOrder },
  });
}

export function updateCategory(id: number, { name, sortOrder }: CategoryInput) {
  return apiRequest<Category | void>(`/categories/${id}`, {
    method: 'PUT',
    body: { name, sortOrder },
  });
}

export function isValidCategory({ name, sortOrder }: CategoryInput): boolean {
  // Category.SortOrder arka uçta 32 bit işaretli tam sayıdır.
  return (
    name.tr.trim().length > 0 &&
    name.tr.length <= 100 &&
    (name.en?.length ?? 0) <= 100 &&
    (name.zh?.length ?? 0) <= 100 &&
    Number.isInteger(sortOrder) &&
    sortOrder >= -2_147_483_648 &&
    sortOrder <= 2_147_483_647
  );
}
