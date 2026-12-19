import { afterEach, expect, it } from 'vitest';
import { resetCategories } from '../../mocks/handlers/categories';
import { createCategory } from '../categories/categoryApi';
import { newIdempotencyKey, setTokenProvider } from '../../shared/api/client';
import { getMenu } from '../menu/menuApi';
import { sendOrder } from '../menu/orderApi';
import { createProduct, getProducts, setOnMenu, setSoldOut, updateProduct } from './productApi';
import { saveIngredient } from './ingredientApi';

const manager = () => setTokenProvider(() => 'mock-token-1');
const table = () => setTokenProvider(() => 'mock-table-token-7');
afterEach(() => {
  setTokenProvider(() => null);
  resetCategories();
});

function order(productId: number, removedIngredientIds: number[] = [], key = newIdempotencyKey()) {
  table();
  return sendOrder({ items: [{ productId, quantity: 2, removedIngredientIds }], customerNote: '' }, key);
}

async function menu() {
  table();
  return (await getMenu()).categories.flatMap(c => c.products);
}

it('H8 AC1 · yeni sipariş 100 TL birim fiyat kullanır, eski sipariş 180 TL kalır', async () => {
  // Verilen
  const key = newIdempotencyKey();
  const old = await order(101, [], key);
  expect(old.total).toBe(180);
  // Ne zaman
  manager();
  const soup = (await getProducts()).find(p => p.id === 101);
  if (!soup) throw new Error('Mercimek Çorbası');
  await updateProduct(101, { ...soup, price: 100 });
  // O zaman
  expect((await menu()).find(p => p.id === 101)).toMatchObject({
    price: 100, name: soup.name, description: soup.description, isFeatured: soup.isFeatured,
  });
  expect((await order(101)).items[0].unitPrice).toBe(100);
  expect((await order(101, [], key)).total).toBe(180);
});

it('B5.4 · yeni kategoriye eklenen ürün müşteri menüsünde aynı kategoride görünür', async () => {
  // Verilen
  manager();
  const category = await createCategory({ name: { tr: 'Tatlılar' }, sortOrder: 20 });
  if (!category) throw new Error('Kategori oluşturulamadı');
  // Ne zaman
  await createProduct({ categoryId: category.id, name: { tr: 'Sütlaç' }, price: 75 });
  table();
  const result = await getMenu();
  // O zaman
  expect(result.categories.find(c => c.id === category.id)?.products)
    .toMatchObject([{ name: { tr: 'Sütlaç' }, price: 75 }]);
});

it('B4-M7 · menüden kaldırılan ürün müşteriye görünmez', async () => {
  // Verilen
  manager();
  // Ne zaman
  await setOnMenu(201, false);
  // O zaman
  expect((await menu()).some(p => p.id === 201)).toBe(false);
});

it('B4-M8 · tükenen bileşen paket siparişini engeller', async () => {
  // Verilen
  manager();
  await setSoldOut(201, true);
  // Ne zaman
  const result = order(501);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 409, code: 'PRODUCT_UNAVAILABLE' });
});

it('B4-M30 · paket siparişinden malzeme çıkarılamaz', async () => {
  // Verilen
  const bundle = 501;
  // Ne zaman
  const result = order(bundle, [1001]);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 409, code: 'INGREDIENT_NOT_REMOVABLE' });
});

it('B3-Ingredient · pasif malzeme menüden çıkar, eski siparişte kalır', async () => {
  // Verilen
  const key = newIdempotencyKey();
  await order(101, [1001], key);
  manager();
  // Ne zaman
  await saveIngredient(101, { name: { tr: 'Limon' }, isActive: false, isRemovable: true }, 1001);
  // O zaman
  expect((await menu()).find(p => p.id === 101)?.ingredients).toEqual([]);
  expect((await order(101, [1001], key)).items[0].removedIngredients[0].id).toBe(1001);
  await expect(order(101, [1001])).rejects.toMatchObject({ status: 409 });
});

it('B4-M31 · yeni ürünün alerjenleri ve öne çıkarma işareti menüye yansır', async () => {
  // Verilen
  manager();
  const data = { categoryId: 3, name: { tr: 'Süt' }, price: 20, allergens: ['süt'], isFeatured: true };
  // Ne zaman
  await createProduct(data);
  // O zaman
  expect(await menu()).toContainEqual(expect.objectContaining({ name: data.name, allergens: ['süt'], isFeatured: true }));
});

it('B4-M7 · menüden kaldırılan bileşen paketi kullanılamaz yapar', async () => {
  // Verilen
  expect((await menu()).find(p => p.id === 501)?.isAvailable).toBe(true);
  manager();
  // Ne zaman
  await setOnMenu(201, false);
  // O zaman
  expect((await menu()).find(p => p.id === 501)?.isAvailable).toBe(false);
});

it('B4-M7 · menüden kaldırılan ürün eski sepetten sipariş edilemez', async () => {
  // Verilen
  manager();
  await setOnMenu(201, false);
  // Ne zaman
  const result = order(201);
  // O zaman
  await expect(result).rejects.toMatchObject({ status: 409, code: 'PRODUCT_UNAVAILABLE' });
});

it('B4-M8 · bileşen tekrar satışa açıldığında paket yeniden sipariş edilebilir', async () => {
  // Verilen
  manager();
  await setSoldOut(201, true);
  expect((await menu()).find(p => p.id === 501)?.isAvailable).toBe(false);
  manager();
  // Ne zaman
  await setSoldOut(201, false);
  // O zaman
  expect((await order(501)).items[0].productId).toBe(501);
});
