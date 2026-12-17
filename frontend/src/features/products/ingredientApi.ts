import { apiRequest } from '../../shared/api/client';
import type { IngredientRef } from '../../shared/contract';

export interface IngredientInput {
  name: IngredientRef['name'];
  isActive: boolean;
  isRemovable: boolean;
}
export type Ingredient = IngredientRef & IngredientInput;

export function isIngredientInput(value: unknown): value is IngredientInput {
  if (!value || typeof value !== 'object' || !('name' in value) || !value.name
    || typeof value.name !== 'object' || !('tr' in value.name)) return false;
  return typeof value.name.tr === 'string' && !!value.name.tr.trim()
    && Object.values(value.name).every(text => typeof text === 'string')
    && 'isActive' in value && typeof value.isActive === 'boolean'
    && 'isRemovable' in value && typeof value.isRemovable === 'boolean';
}

export function isIngredient(value: unknown): value is Ingredient {
  return isIngredientInput(value) && 'id' in value && Number.isSafeInteger(value.id);
}

// B5.4 · Yazma yanıtları tanımlanana kadar başarılı kayıttan sonra ürünler yeniden okunur.
export async function saveIngredient(productId: number, input: IngredientInput, id?: number) {
  if (!isIngredientInput(input)) throw new RangeError('ingredient');
  const { name, isActive, isRemovable } = input;
  const body = { name: { ...name, tr: name.tr.trim() }, isActive, isRemovable };
  return id === undefined
    ? apiRequest<unknown>(`/products/${productId}/ingredients`, { method: 'POST', body })
    : apiRequest<unknown>(`/ingredients/${id}`, { method: 'PUT', body });
}
