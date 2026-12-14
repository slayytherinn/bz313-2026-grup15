import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { categories } from '../../mocks/data';
import { setTokenProvider } from '../../shared/api/client';
import {
  getCategories,
  createCategory,
  updateCategory,
  isValidCategory,
} from './categoryApi';

const input = {
  name: {
    tr: 'Salatalar',
    en: 'Salads',
    zh: '沙拉',
  },
  sortOrder: 5,
};

describe('Kategori yönetimi', () => {
  beforeEach(() => {
    setTokenProvider(() => 'mock-token-1');
  });

  afterEach(() => {
    setTokenProvider(() => null);
  });

  it('Kategoriler listelenir', async () => {
    server.use(
      http.get('/api/categories', () =>
        HttpResponse.json(categories)
      )
    );

    const result = await getCategories();

    expect(result).toHaveLength(5);
    expect(result[0].name.tr)
      .toBe('Kampanyalı Menüler');
  });

  it('Yönetici yeni kategori ekler', async () => {
    let received: unknown;

    server.use(
      http.post('/api/categories', async ({ request }) => {
        expect(request.headers.get('Authorization'))
          .toBe('Bearer mock-token-1');

        received = await request.json();

        return HttpResponse.json(
          { id: 6, ...input },
          { status: 201 }
        );
      })
    );

    await createCategory(input);

    expect(received).toEqual(input);
  });

  it('Yönetici kategoriyi günceller', async () => {
    let received: unknown;

    server.use(
      http.put('/api/categories/1', async ({ request }) => {
        received = await request.json();

        return HttpResponse.json({
          id: 1,
          ...input,
        });
      })
    );

    await updateCategory(1, input);

    expect(received).toEqual(input);
  });

  it('Türkçe kategori adı zorunludur', () => {
    expect(isValidCategory({
      ...input,
      name: { tr: ' ' },
    })).toBe(false);
  });

  it('Kategori adı 100 karakteri geçemez', () => {
    expect(isValidCategory({
      ...input,
      name: { tr: 'a'.repeat(101) },
    })).toBe(false);
  });

  it('Geçerli kategori kabul edilir', () => {
    expect(isValidCategory(input)).toBe(true);
  });

  it('Oturumsuz istek reddedilir', async () => {
    setTokenProvider(() => null);

    server.use(
      http.get('/api/categories', () =>
        HttpResponse.json({}, { status: 401 })
      )
    );

    await expect(getCategories())
      .rejects.toMatchObject({ status: 401 });
  });

  it('Kasiyer kategori ekleyemez', async () => {
    setTokenProvider(() => 'mock-token-2');

    server.use(
      http.post('/api/categories', () =>
        HttpResponse.json({}, { status: 403 })
      )
    );

    await expect(createCategory(input))
      .rejects.toMatchObject({ status: 403 });
  });

  it('Geçersiz kategori isteği reddedilir', async () => {
    server.use(
      http.post('/api/categories', () =>
        HttpResponse.json(
          { code: 'VALIDATION_FAILED' },
          { status: 400 }
        )
      )
    );

    await expect(createCategory({
      ...input,
      name: { tr: '' },
    })).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED',
    });
  });
});