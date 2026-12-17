import { categories } from '../data';
import { setTokenProvider } from '../../shared/api/client';
import { getMenu } from '../../features/menu/menuApi';
import {
  getCategories, createCategory, updateCategory, type CategoryInput,
} from '../../features/categories/categoryApi';
import { resetCategories } from './categories';

const input: CategoryInput = { name: { tr: 'Salatalar', en: 'Salads', zh: '沙拉' }, sortOrder: 5 };
const url = '/api/categories';
const manager = { Authorization: 'Bearer mock-token-1' };

afterEach(() => {
  resetCategories();
  setTokenProvider(() => null);
});

describe('Kategori MSW işlemleri', () => {
  beforeEach(() => {
    setTokenProvider(() => 'mock-token-1');
  });

  it('B4-M31 · GET kayıtları sıra numarasına göre döndürür', async () => {
    // Verilen
    await updateCategory(1, { ...input, sortOrder: 8 });
    // Ne zaman
    const response = await fetch(url, { headers: manager });
    // O zaman
    expect(response.status).toBe(200);
    const rows = await response.json();
    expect(rows).toHaveLength(5);
    expect(rows.map((row: CategoryInput) => row.sortOrder)).toEqual([0, 2, 3, 4, 8]);
  });

  it('B5.4 · POST yeni kimlikle oluşturulan kategoriyi listeye ekler', async () => {
    // Verilen
    const body = JSON.stringify(input);
    // Ne zaman
    const response = await fetch(url, { method: 'POST', headers: manager, body });
    // O zaman
    expect(response.status).toBe(201);
    expect(await response.json()).toEqual({ id: 6, ...input });
    expect(await getCategories()).toEqual([...categories, { id: 6, ...input }]);
  });

  it('B5.4 · PUT yalnızca seçilen kaydı değiştirir', async () => {
    // Verilen
    const updated = { ...input, sortOrder: 1 };
    // Ne zaman
    const response = await fetch(url + '/1', {
      method: 'PUT', headers: manager, body: JSON.stringify(updated),
    });
    // O zaman
    expect(response.status).toBe(200);
    const result = await response.json();
    expect(result).toEqual({ id: 1, ...updated });
    expect(await getCategories()).toEqual(categories.map((c) => c.id === 1 ? result : c));
  });

  describe.each([
    ['Oturumsuz', null, 401], ['Geçersiz token', 'bad-token', 401],
    ['Cashier', 'mock-token-2', 403], ['Waiter', 'mock-token-3', 403],
    ['Printer', 'mock-token-4', 403], ['Masa', 'mock-table-token-7', 403],
  ] as const)('%s', (_, token, status) => {
    it.each([
      ['GET', () => getCategories()],
      ['POST', () => createCategory(input)],
      ['PUT', () => updateCategory(1, input)],
    ] as const)('B6 · %s erişimi reddedilir', async (_, run) => {
      // Verilen
      setTokenProvider(() => token);
      // Ne zaman
      const result = run();
      // O zaman
      const expected = status === 403 ? { status, code: 'FORBIDDEN_ROLE' } : { status };
      await expect(result).rejects.toMatchObject(expected);
      setTokenProvider(() => 'mock-token-1');
      expect(await getCategories()).toEqual(categories);
    });
  });

  it.each([
    { name: { tr: '' } }, { name: { tr: '  ' } }, { name: { en: 'Soup' } },
    { name: { tr: 'a'.repeat(101) } }, { name: { tr: 'A', en: 'b'.repeat(101) } },
    { name: { tr: 'A', zh: '汤'.repeat(101) } }, { name: { tr: 'A', en: 1 } },
    { sortOrder: 1.5 }, { sortOrder: -2147483649 }, { sortOrder: 2147483648 },
  ])('B1.3 · Geçersiz POST kaydedilmez (%#)', async (change) => {
    // Verilen
    const body = JSON.stringify({ ...input, ...change });
    // Ne zaman
    const response = await fetch(url, { method: 'POST', headers: manager, body });
    // O zaman
    expect(response.status).toBe(400);
    expect(await response.json()).toMatchObject({ status: 400, code: 'VALIDATION_FAILED' });
    expect(await getCategories()).toEqual(categories);
  });

  it('B1.3 · Geçersiz PUT eski kaydı korur', async () => {
    // Verilen
    const invalid = { ...input, sortOrder: 2147483648 };
    // Ne zaman
    const result = updateCategory(1, invalid);
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 400, code: 'VALIDATION_FAILED' });
    expect(await getCategories()).toEqual(categories);
  });

  it('B1.2 · Olmayan kategori güncellenemez', async () => {
    // Verilen
    const id = 999;
    // Ne zaman
    const result = updateCategory(id, input);
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 404, code: 'NOT_FOUND' });
  });
});

it.each(['POST', 'PUT'])('B5.4 · %s değişikliği müşteri menüsüne yansır', async (method) => {
  // Verilen
  setTokenProvider(() => 'mock-token-1');
  const id = method === 'POST' ? 6 : 1;
  // Ne zaman
  if (method === 'POST') await createCategory(input);
  else await updateCategory(id, input);
  setTokenProvider(() => 'mock-table-token-7');
  const menu = await getMenu();
  // O zaman
  expect(menu.categories.find((c) => c.id === id)).toMatchObject(input);
});
