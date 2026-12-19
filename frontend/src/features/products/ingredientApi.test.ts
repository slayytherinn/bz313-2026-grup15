import { afterEach, beforeEach, expect, it } from 'vitest';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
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
  expect(await ingredients()).toContainEqual(expect.objectContaining({
    ...input, name: { tr: 'Nane', en: '', zh: '' },
  }));
});

it('B3-Ingredient · pasif malzeme silinmez', async () => {
  // Verilen
  const item = { ...input, isActive: false };
  // Ne zaman
  await saveIngredient(101, item, 1001);
  // O zaman
  expect(await ingredients()).toEqual([{ ...item, id: 1001, name: { tr: 'Nane', en: '', zh: '' } }]);
});

it('B5.4 · POST yalnız ad ve çıkarılabilirlik alanlarını gönderir', async () => {
  // Verilen
  let body: unknown;
  server.use(http.post('/api/products/101/ingredients', async ({ request }) => {
    body = await request.json();
    return HttpResponse.json({ ...input, id: 1002, productId: 101 }, { status: 201 });
  }));
  // Ne zaman
  await saveIngredient(101, input);
  // O zaman
  expect(body).toEqual({ name: { tr: 'Nane', en: '', zh: '' }, isRemovable: false });
});

it('B5.4 · yeni malzeme varsayılan olarak aktif ve çıkarılabilir döner', async () => {
  // Verilen
  const name = { tr: ' Nane ', en: ' Mint ', zh: ' 薄荷 ' };
  // Ne zaman
  const result = await saveIngredient(101, { name });
  // O zaman
  expect(result).toEqual({
    id: expect.any(Number), productId: 101, isActive: true, isRemovable: true,
    name: { tr: 'Nane', en: 'Mint', zh: '薄荷' },
  });
});

it('B5.4 · kısmi PUT gönderilmeyen ad ve çıkarılabilirliği korur', async () => {
  // Verilen
  const [original] = (await ingredients()) ?? [];
  // Ne zaman
  const result = await saveIngredient(101, { isActive: false }, 1001);
  // O zaman
  expect(result).toEqual({ ...original, productId: 101, isActive: false });
  expect(await ingredients()).toEqual([{ ...original, isActive: false }]);
});

it.each(['tr', 'en', 'zh'])('B1.3 · %s malzeme adı 100 karakter kabul eder', async lang => {
  // Verilen
  const text = 'a'.repeat(100);
  // Ne zaman
  const result = await saveIngredient(101, { name: { tr: 'Nane', [lang]: text } });
  // O zaman
  expect(result.name).toMatchObject({ [lang]: text });
});

it.each(['tr', 'en', 'zh'])('B1.3 · %s malzeme adı 101 karakter olamaz', async lang => {
  // Verilen
  const name = { tr: 'Nane', [lang]: 'a'.repeat(101) };
  // Ne zaman
  const result = saveIngredient(101, { name });
  // O zaman
  await expect(result).rejects.toThrow(RangeError);
});

it.each([
  ['boş Türkçe ad', { name: { tr: ' ' } }, undefined],
  ['pasif oluşturma', { ...input, isActive: false }, undefined],
  ['boş güncelleme', {}, 1001],
] as const)('B5.4 · %s engellenir', async (_, data, id) => {
  // Verilen
  const productId = 101;
  // Ne zaman
  const result = saveIngredient(productId, data, id);
  // O zaman
  await expect(result).rejects.toThrow(RangeError);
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
