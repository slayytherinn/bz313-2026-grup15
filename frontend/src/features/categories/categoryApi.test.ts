import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { categories } from '../../mocks/data';
import { setTokenProvider } from '../../shared/api/client';
import { ErrorCodes } from '../../shared/contract';
import {
  getCategories,
  createCategory,
  updateCategory,
  isValidCategory,
  type CategoryInput,
} from './categoryApi';

const input: CategoryInput = {
  name: { tr: 'Salatalar', en: 'Salads', zh: '沙拉' },
  sortOrder: 5,
};

const endpoint = '/api/categories';
const operations = [
  { method: 'GET', path: endpoint, run: () => getCategories() },
  { method: 'POST', path: endpoint, run: () => createCategory(input) },
  { method: 'PUT', path: endpoint + '/6', run: () => updateCategory(6, input) },
];

describe('Kategori yönetimi', () => {
  beforeEach(() => setTokenProvider(() => 'mock-token-1'));
  afterEach(() => setTokenProvider(() => null));

  it('B5.4 · GET tüm kategorileri getirir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json(categories)));
    // Ne zaman
    const result = await getCategories();
    // O zaman
    expect(result).toHaveLength(5);
    expect(result).toEqual(categories);
  });

  it('B4-M31 · Sırasız gelen kategoriler sortOrder ile listelenir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json([...categories].reverse())));
    // Ne zaman
    const result = await getCategories();
    // O zaman
    expect(result[0].name.tr).toBe('Kampanyalı Menüler');
    expect(result.map((category) => category.id)).toEqual([5, 1, 2, 3, 4]);
  });

  it('B5.4 · Yönetici POST ile çok dilli kategori ekler', async () => {
    // Verilen
    let received: unknown;
    server.use(http.post(endpoint, async ({ request }) => {
      received = await request.json();
      return HttpResponse.json({ id: 6, ...input }, { status: 201 });
    }));
    // Ne zaman
    const result = await createCategory(input);
    // O zaman
    expect(received).toEqual(input);
    expect(result).toEqual({ id: 6, ...input });
  });

  it('B5.4 · Yönetici PUT ile seçilen kategoriyi günceller', async () => {
    // Verilen
    let received: unknown;
    const category = { id: 6, ...input };
    server.use(http.put('/api/categories/6', async ({ request }) => {
      received = await request.json();
      return HttpResponse.json({ id: 6, ...input });
    }));
    // Ne zaman
    const result = await updateCategory(6, category);
    // O zaman
    expect(received).toEqual(input);
    expect(result).toEqual({ id: 6, ...input });
  });

  it.each(operations)('B5.4 · $method yönetici tokenını taşır', async ({ method, path, run }) => {
    // Verilen
    let auth: string | null = null;
    server.use(http.all(path, ({ request }) => {
      auth = request.headers.get('Authorization');
      return HttpResponse.json(method === 'GET' ? categories : { id: 6, ...input });
    }));
    // Ne zaman
    await run();
    // O zaman
    expect(auth).toBe('Bearer mock-token-1');
  });

  it.each(operations)('B5.4 · Oturumsuz $method isteği 401 döner', async ({ path, run }) => {
    // Verilen
    setTokenProvider(() => null);
    server.use(http.all(path, ({ request }) =>
      request.headers.has('Authorization')
        ? HttpResponse.json(categories)
        : new HttpResponse(null, { status: 401 })
    ));
    // Ne zaman
    const result = run();
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 401 });
  });

  it.each(operations)('B5.4 · Kasiyerin $method isteği 403 döner', async ({ path, run }) => {
    // Verilen
    setTokenProvider(() => 'mock-token-2');
    server.use(http.all(path, ({ request }) =>
      request.headers.get('Authorization') === 'Bearer mock-token-2'
        ? HttpResponse.json({ code: ErrorCodes.ForbiddenRole }, { status: 403 })
        : HttpResponse.json(categories)
    ));
    // Ne zaman
    const result = run();
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 403, code: 'FORBIDDEN_ROLE' });
  });

  it.each(['POST', 'PUT'])('B1.3 · %s doğrulama hatası alan bilgisiyle iletilir', async (method) => {
    // Verilen
    const invalid = { ...input, name: { tr: '' } };
    const errors = { 'name.tr': ['Türkçe ad zorunludur.'] };
    const handler = () => HttpResponse.json(
      { code: ErrorCodes.ValidationFailed, errors }, { status: 400 }
    );
    server.use(
      method === 'POST'
        ? http.post(endpoint, handler)
        : http.put('/api/categories/6', handler)
    );
    // Ne zaman
    const result = method === 'POST'
      ? createCategory(invalid)
      : updateCategory(6, invalid);
    // O zaman
    await expect(result).rejects.toMatchObject({
      status: 400, code: 'VALIDATION_FAILED', problem: { errors },
    });
  });

  it('B1.2 · PUT bulunamayan kategori için 404 hatasını iletir', async () => {
    // Verilen
    server.use(http.put('/api/categories/99', () =>
      HttpResponse.json({ code: ErrorCodes.NotFound }, { status: 404 })
    ));
    // Ne zaman
    const result = updateCategory(99, input);
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 404, code: 'NOT_FOUND' });
  });
});

describe('Kategori doğrulaması', () => {
  it.each(['', '   '])('B1.3 · Türkçe ad "%s" olamaz', (tr) => {
    // Verilen
    const category = { ...input, name: { ...input.name, tr } };
    // Ne zaman
    const valid = isValidCategory(category);
    // O zaman
    expect(valid).toBe(false);
  });

  it.each([
    { tr: 'Salatalar' },
    { tr: 'Salatalar', en: '', zh: '' },
    input.name,
  ])('B1.3 · Geçerli kategori adı kabul edilir (%j)', (name) => {
    // Verilen
    const category = { ...input, name };
    // Ne zaman
    const valid = isValidCategory(category);
    // O zaman
    expect(valid).toBe(true);
  });

  it.each(['tr', 'en', 'zh'])('B1.3 · %s adı 100 karakter olabilir', (lang) => {
    // Verilen
    const name = { ...input.name, [lang]: 'a'.repeat(100) };
    // Ne zaman
    const valid = isValidCategory({ ...input, name });
    // O zaman
    expect(valid).toBe(true);
  });

  it.each(['tr', 'en', 'zh'])('B1.3 · %s adı 101 karakter olamaz', (lang) => {
    // Verilen
    const name = { ...input.name, [lang]: 'a'.repeat(101) };
    // Ne zaman
    const valid = isValidCategory({ ...input, name });
    // O zaman
    expect(valid).toBe(false);
  });

  it.each([
    [0, true], [1.5, false], [NaN, false], [Infinity, false],
    [-2147483648, true], [2147483647, true],
    [-2147483649, false], [2147483648, false],
  ] as const)('B3-Category · sortOrder %s için geçerlilik %s', (sortOrder, expected) => {
    // Verilen
    const category = { ...input, sortOrder };
    // Ne zaman
    const valid = isValidCategory(category);
    // O zaman
    expect(valid).toBe(expected);
  });
});
