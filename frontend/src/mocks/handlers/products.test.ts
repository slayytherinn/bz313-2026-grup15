import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import {
  createProduct, getProducts, updateProduct, type AdminProduct, type ProductInput,
} from '../../features/products/productApi';
import { apiRequest, setTokenProvider } from '../../shared/api/client';
import { ErrorCodes } from '../../shared/contract';
import { products } from '../data';
import { resetProducts } from './products';

const input: ProductInput = {
  categoryId: 3,
  isBundle: false,
  name: { tr: 'Çay', en: 'Tea', zh: '茶' },
  description: { tr: 'Sıcak', en: 'Hot', zh: '热' },
  price: 25.75,
  isFeatured: true,
  allergens: [],
};

const hidden: AdminProduct = {
  ...input, id: 601, description: { tr: 'Soğuk' }, isFeatured: false, allergens: ['süt'],
  isOnMenu: false, isSoldOut: true, isBundle: false, imageUrl: '/images/products/601.jpg',
};

beforeEach(() => {
  setTokenProvider(() => 'mock-token-1');
});

afterEach(() => {
  setTokenProvider(() => null);
});

it('B5.4 · Manager menü dışındaki ürünleri de görür', async () => {
  // Verilen
  resetProducts([hidden]);
  // Ne zaman
  const result = await getProducts();
  // O zaman
  expect(result).toEqual([{ ...hidden, bundleItems: [], ingredients: [] }]);
});

it('B5.4 · oluşturulan ürün sonraki yönetici listesinde yer alır', async () => {
  // Verilen
  const before = await getProducts();
  // Ne zaman
  const created = await createProduct(input);
  const after = await getProducts();
  // O zaman
  expect(created).toMatchObject({ ...input, id: expect.any(Number), isOnMenu: true });
  expect(after).toEqual([...before, created]);
});

it('B5.4 · tam PUT aynı ürünü günceller ve ayrı uçların alanlarını korur', async () => {
  // Verilen
  resetProducts([hidden]);
  const changes = { name: { tr: 'Buzlu çay' }, price: 40, categoryId: 2 };
  // Ne zaman
  const updated = await updateProduct(hidden.id, { ...hidden, ...changes });
  // O zaman
  expect(updated).toEqual({ ...hidden, ...changes, bundleItems: [], ingredients: [] });
  expect(await getProducts()).toEqual([updated]);
});

it('B5.4 · paket yanıtında bileşen adları bulunur', async () => {
  // Verilen
  const id = 501;
  // Ne zaman
  const bundle = (await getProducts()).find(p => p.id === id);
  // O zaman
  expect(bundle?.bundleItems).toContainEqual(expect.objectContaining({ productId: 201, name: products[1].name }));
});

it('B5.4 · yönetici güncellemesi ortak müşteri verisini değiştirmez', async () => {
  // Verilen
  const before = structuredClone(products);
  // Ne zaman
  await updateProduct(101, input);
  // O zaman
  expect(products).toEqual(before);
});

it('B5.4 · sıfırlama ürünleri başlangıç durumuna döndürür', async () => {
  // Verilen
  const initial = await getProducts();
  await createProduct(input);
  // Ne zaman
  resetProducts();
  // O zaman
  expect(await getProducts()).toEqual(initial);
});

it('B1.2 · bulunmayan ürünü güncelleme 404 döner', async () => {
  // Verilen
  const id = 9999;
  // Ne zaman
  const result = updateProduct(id, input);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 404, code: ErrorCodes.NotFound });
});

describe.each([
  { method: 'GET', send: () => getProducts() },
  { method: 'POST', send: () => createProduct(input) },
  { method: 'PUT', send: () => updateProduct(101, input) },
])('B5.4 · $method', ({ send }) => {
  it.each([null, 'invalid'])('oturum geçersizse 401 döner (%s)', async token => {
    // Verilen
    setTokenProvider(() => token);
    // Ne zaman
    const result = send();
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 401 });
  });

  it.each([
    ['Cashier', 'mock-token-2'],
    ['Waiter', 'mock-token-3'],
    ['Printer', 'mock-token-4'],
    ['Masa', 'mock-table-token-7'],
  ])('%s için 403 döner', async (_, token) => {
    // Verilen
    setTokenProvider(() => token);
    // Ne zaman
    const result = send();
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 403, code: ErrorCodes.ForbiddenRole });
  });
});

describe.each([
  { method: 'POST', path: '/products' },
  { method: 'PUT', path: '/products/101' },
] as const)('B1.3 · $method', ({ method, path }) => {
  it.each([
    { price: 0 },
    { price: 1.001 },
    { name: { tr: ' ' } },
    { description: { tr: 'a'.repeat(501) } },
    { categoryId: 1.5 },
    { isBundle: true, bundleItems: [{ productId: 201, quantity: 1 }] },
  ])('geçersiz alan için 400 döner (%j)', async invalid => {
    // Verilen
    const body = { ...input, ...invalid };
    // Ne zaman
    const result = apiRequest(path, { method, body });
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 400, code: ErrorCodes.ValidationFailed });
  });
});
