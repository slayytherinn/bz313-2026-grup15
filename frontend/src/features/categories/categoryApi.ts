import { apiRequest } from '../../shared/api/client';
import type { LocalizedText } from '../../shared/i18n/localized';

export interface CategoryInput {
  name: LocalizedText;
  sortOrder: number;
}

export interface Category extends CategoryInput {
  id: number;
}

export function getCategories(signal?: AbortSignal) {
  return apiRequest<Category[]>('/categories', { signal });
}

export function createCategory(body: CategoryInput) {
  return apiRequest<void>('/categories', {
    method: 'POST',
    body,
  });
}

export function updateCategory(
  id: number,
  body: CategoryInput
) {
  return apiRequest<void>(`/categories/${id}`, {
    method: 'PUT',
    body,
  });
}

export function isValidCategory(
  category: CategoryInput
): boolean {
  const { name, sortOrder } = category;

  return (
    name.tr.trim().length > 0 &&
    name.tr.length <= 100 &&
    (name.en?.length ?? 0) <= 100 &&
    (name.zh?.length ?? 0) <= 100 &&
    Number.isInteger(sortOrder)
  );
}