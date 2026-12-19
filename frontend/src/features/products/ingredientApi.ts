import { apiRequest } from '../../shared/api/client';
import type { ProductResponse } from './productApi';

export type Ingredient = ProductResponse['ingredients'][number];
export type IngredientInput = Omit<Ingredient, 'id'>;
type IngredientDto = Ingredient & { productId: number };

export function cleanIngredientName(name: unknown) {
  if (!name || typeof name !== 'object' || !('tr' in name) || typeof name.tr !== 'string') return;
  const en = 'en' in name ? name.en ?? '' : '';
  const zh = 'zh' in name ? name.zh ?? '' : '';
  if (typeof en !== 'string' || typeof zh !== 'string') return;
  const result = { tr: name.tr.trim(), en: en.trim(), zh: zh.trim() };
  if (result.tr && Object.values(result).every(text => text.length <= 100)) return result;
}

export function isIngredient(value: unknown): value is Ingredient {
  return !!value && typeof value === 'object' && 'id' in value && Number.isSafeInteger(value.id)
    && 'name' in value && !!cleanIngredientName(value.name)
    && 'isActive' in value && typeof value.isActive === 'boolean'
    && 'isRemovable' in value && typeof value.isRemovable === 'boolean';
}

// B5.4 · POST aktif oluşturur. PUT yalnızca gönderilen alanları değiştirir.
export async function saveIngredient(productId: number, input: Partial<IngredientInput>, id?: number) {
  const { isActive, isRemovable } = input;
  const name = cleanIngredientName(input.name);
  if (isActive !== undefined && typeof isActive !== 'boolean') throw new RangeError('ingredient');
  if (isRemovable !== undefined && typeof isRemovable !== 'boolean') throw new RangeError('ingredient');
  if (input.name !== undefined && !name) throw new RangeError('ingredient');
  if (id === undefined && (!name || isActive === false)) throw new RangeError('ingredient');
  if (!name && isActive === undefined && isRemovable === undefined) throw new RangeError('ingredient');
  return id === undefined
    ? apiRequest<IngredientDto>(`/products/${productId}/ingredients`, { method: 'POST', body: { name, isRemovable } })
    : apiRequest<IngredientDto>(`/ingredients/${id}`, { method: 'PUT', body: { name, isActive, isRemovable } });
}
