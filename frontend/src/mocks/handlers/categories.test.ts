import { server } from '../server';
import { setTokenProvider } from '../../shared/api/client';
import {
  getCategories,
  createCategory,
  updateCategory,
} from '../../features/categories/categoryApi';
import { createCategoryHandlers } from './categories';

const input = {
  name: {
    tr: 'Salatalar',
    en: 'Salads',
    zh: '沙拉',
  },
  sortOrder: 5,
};

describe('Kategori Mock API', () => {
  beforeEach(() => {
    server.use(...createCategoryHandlers());
    setTokenProvider(() => 'mock-token-1');
  });

  afterEach(() => {
    setTokenProvider(() => null);
  });

  it('Kategoriler sıralı listelenir', async () => {
    const result = await getCategories();

    expect(result).toHaveLength(5);
    expect(result[0].sortOrder).toBe(0);
  });

  it('Yeni kategori listeye eklenir', async () => {
    await createCategory(input);

    const result = await getCategories();

    expect(result).toHaveLength(6);
    expect(result).toContainEqual({
      id: 6,
      ...input,
    });
  });

  it('Kategori güncellenir', async () => {
    await updateCategory(1, {
      ...input,
      sortOrder: 2,
    });

    const result = await getCategories();

    expect(result.find(c => c.id === 1)).toEqual({
      id: 1,
      ...input,
      sortOrder: 2,
    });
  });

  it('Oturumsuz erişim reddedilir', async () => {
    setTokenProvider(() => null);

    await expect(getCategories())
      .rejects.toMatchObject({ status: 401 });
  });

  it('Kasiyer kategori yönetemez', async () => {
    setTokenProvider(() => 'mock-token-2');

    await expect(getCategories())
      .rejects.toMatchObject({ status: 403 });

    await expect(createCategory(input))
      .rejects.toMatchObject({ status: 403 });

    await expect(updateCategory(1, input))
      .rejects.toMatchObject({ status: 403 });
  });

  it('Boş kategori adı reddedilir', async () => {
    await expect(createCategory({
      ...input,
      name: { tr: '' },
    })).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED',
    });
  });

  it('Olmayan kategori güncellenemez', async () => {
    await expect(updateCategory(999, input))
      .rejects.toMatchObject({ status: 404 });
  });
});