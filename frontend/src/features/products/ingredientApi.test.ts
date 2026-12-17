import { afterEach, beforeEach, expect, it } from 'vitest';
import { setTokenProvider } from '../../shared/api/client';
import { getProducts } from './productApi';
import { parseProductList } from './parseProductList';
import { saveIngredient } from './ingredientApi';

const input = { name: { tr: 'Nane' }, isActive: true, isRemovable: false };
beforeEach(() => setTokenProvider(() => 'mock-token-1'));
afterEach(() => setTokenProvider(() => null));
async function ingredients() {
  return parseProductList(await getProducts()).find(p => p.id === 101)?.ingredients;
}

it('B5.4 · eklenen malzeme ilgili üründe gösterilir', async () => {
  // Verilen
  const productId = 101;
  // Ne zaman
  await saveIngredient(productId, input);
  // O zaman
  expect(await ingredients()).toContainEqual(expect.objectContaining(input));
});

it('B3-Ingredient · pasif malzeme silinmez', async () => {
  // Verilen
  const item = { ...input, isActive: false };
  // Ne zaman
  await saveIngredient(101, item, 1001);
  // O zaman
  expect(await ingredients()).toEqual([{ ...item, id: 1001 }]);
});

it.each([[null, 401], ['mock-token-2', 403]] as const)('B5.4 · ekleme (%s) %i', async (token, status) => {
  // Verilen
  setTokenProvider(() => token);
  // Ne zaman
  const result = saveIngredient(101, input);
  // O zaman
  await expect(result).rejects.toMatchObject({ status });
});

it.each([[null, 401], ['mock-token-2', 403]] as const)('B5.4 · düzenleme (%s) %i', async (token, status) => {
  // Verilen
  setTokenProvider(() => token);
  // Ne zaman
  const result = saveIngredient(101, input, 1001);
  // O zaman
  await expect(result).rejects.toMatchObject({ status });
});

it.each([[999, undefined, 404], [101, 999, 404], [501, undefined, 400]] as const)(
  'B5.4 · geçersiz hedef (%i, %s) %i', async (productId, id, status) => {
    // Verilen
    const data = { ...input };
    // Ne zaman
    const result = saveIngredient(productId, data, id);
    // O zaman
    await expect(result).rejects.toMatchObject({ status });
  },
);
