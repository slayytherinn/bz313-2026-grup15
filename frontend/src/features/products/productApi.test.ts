import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract/errorCodes';
import {
  createProduct, getProducts, updateProduct, type ProductResponse, type ProductInput,
} from './productApi';

const input = {
  categoryId: 3,
  isBundle: false,
  name: { tr: 'Mantı', en: 'Dumplings', zh: '饺子' },
  description: { tr: 'Yoğurtlu', en: 'With yogurt', zh: '配酸奶' },
  price: 180.25,
  isFeatured: false,
  allergens: ['gluten'],
} satisfies ProductInput;

const product: ProductResponse = {
  ...input, id: 301, isOnMenu: false, isSoldOut: false, isBundle: false, imageUrl: null,
  bundleItems: [],
  ingredients: [{ id: 41, name: { tr: 'Sarımsak' }, isRemovable: true, isActive: false }],
};

const request = vi.fn<typeof fetch>();

beforeEach(() => {
  request.mockReset();
  vi.stubGlobal('fetch', request);
});

afterEach(() => vi.unstubAllGlobals());

it('B5.4 · GET yönetici listesindeki menü dışı ürünleri korur', async () => {
  // Verilen
  const products = [product, { ...product, id: 302, isOnMenu: true, isSoldOut: true }];
  request.mockResolvedValueOnce(Response.json(products));
  // Ne zaman
  const result = await getProducts();
  // O zaman
  expect(request).toHaveBeenCalledWith('/api/products', expect.objectContaining({ method: 'GET' }));
  expect(result).toEqual(products);
});

it('B5.4 · GET iptal sinyalini iletir', async () => {
  // Verilen
  const { signal } = new AbortController();
  request.mockResolvedValueOnce(Response.json([]));
  // Ne zaman
  await getProducts(signal);
  // O zaman
  expect(request.mock.calls[0][1]?.signal).toBe(signal);
});

it('B5.4 · eksik PUT alanlarını doğru ürünün güncel kaydından tamamlar', async () => {
  // Verilen
  const bundleItems = [{ productId: 201, quantity: 2 }, { productId: 302, quantity: 1 }];
  const current = { ...product, id: 501, categoryId: 5, isFeatured: true, isBundle: true,
    bundleItems: bundleItems.map(item => ({ ...item, name: { tr: 'Ürün' } })) };
  request.mockResolvedValueOnce(Response.json([product, current])).mockResolvedValueOnce(Response.json(current));
  // Ne zaman
  await updateProduct(501, { categoryId: 5, name: current.name, price: 200 });
  // O zaman
  expect(request.mock.calls.map(([, init]) => init?.method)).toEqual(['GET', 'PUT']);
  expect(JSON.parse(String(request.mock.calls[1][1]?.body))).toEqual({
    ...input, categoryId: 5, price: 200, isFeatured: true, isBundle: true, bundleItems,
  });
});

it('B5.4 · açıkça kaldırılan işaret ve alerjenleri eski değerlerle değiştirmez', async () => {
  // Verilen
  request.mockResolvedValueOnce(Response.json([{ ...product, isFeatured: true }]))
    .mockResolvedValueOnce(Response.json(product));
  // Ne zaman
  await updateProduct(product.id, { ...input, description: undefined, allergens: [] });
  // O zaman
  expect(JSON.parse(String(request.mock.calls[1][1]?.body))).toEqual({ ...input, allergens: [] });
});

it('B5.4 · eksik alanlar okunamazsa PUT göndermez', async () => {
  // Verilen
  request.mockRejectedValueOnce(new TypeError('Failed to fetch'));
  // Ne zaman
  const result = updateProduct(product.id, { ...input, isFeatured: undefined });
  // O zaman
  await expect(result).rejects.toBeInstanceOf(NetworkError);
  expect(request).toHaveBeenCalledTimes(1);
  expect(request.mock.calls[0][1]?.method).toBe('GET');
});

const writes = [
  { method: 'POST', url: '/api/products', send: createProduct },
  { method: 'PUT', url: '/api/products/301', send: (data: ProductInput) => updateProduct(301, data) },
];

describe.each(writes)('B5.4 · $method', ({ method, url, send }) => {
  const status = method === 'POST' ? 201 : 200;
  const response = { ...product, isOnMenu: method === 'POST' };

  it('B5.4 · kayıt yanıtında pasif malzemeler dahil tam ürünü döndürür', async () => {
    // Verilen
    request.mockResolvedValueOnce(Response.json(response, { status }));
    // Ne zaman
    const result = await send(input);
    // O zaman
    expect(result).toEqual(response);
  });

  it('B5.4 · çok dilli alanları ve sayısal fiyatı doğru adrese gönderir', async () => {
    // Verilen
    request.mockResolvedValueOnce(Response.json(response, { status }));
    // Ne zaman
    await send(input);
    // O zaman
    expect(request).toHaveBeenCalledWith(url, expect.objectContaining({ method }));
    expect(request).toHaveBeenCalledTimes(1);
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toEqual(input);
  });

  it('B5.4 · paket bileşenlerini miktarlarıyla iletir', async () => {
    // Verilen
    const bundleItems = [
      { productId: 302, name: { tr: 'Tavuk Döner' }, quantity: 1 },
      { productId: 201, name: { tr: 'Ayran' }, quantity: 2 },
    ];
    const bundle = { ...response, categoryId: 5, isBundle: true, bundleItems, ingredients: [] };
    request.mockResolvedValueOnce(Response.json(bundle, { status }));
    // Ne zaman
    const result = await send(bundle);
    // O zaman
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toEqual({
      ...input, categoryId: 5, isBundle: true,
      bundleItems: [{ productId: 302, quantity: 1 }, { productId: 201, quantity: 2 }],
    });
    expect(result.bundleItems).toEqual(bundleItems);
  });

  it.each([0.01, 0.29, 99999.99])('B1.3 · %s fiyatını değiştirmez', async price => {
    // Verilen
    request.mockResolvedValueOnce(Response.json({ ...response, price }, { status }));
    // Ne zaman
    await send({ ...input, price });
    // O zaman
    expect(JSON.parse(String(request.mock.calls[0][1]?.body)).price).toBe(price);
  });

  it.each([-50, 0, 1.005, 100000, NaN, Infinity])('B1.3 · geçersiz fiyatı göndermez (%s)', async price => {
    // Verilen
    const invalid = { ...input, price };
    // Ne zaman
    const result = send(invalid);
    // O zaman
    await expect(result).rejects.toThrow('price');
    expect(request).not.toHaveBeenCalled();
  });

  it('B1.3 · yalnızca Türkçe metinlerle alan sınırlarına kadar kayıt yapar', async () => {
    // Verilen
    const name = { tr: 'a'.repeat(100) };
    const description = { tr: 'b'.repeat(500) };
    request.mockResolvedValueOnce(Response.json({ ...response, name, description }, { status }));
    // Ne zaman
    await send({ ...input, name, description });
    // O zaman
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toMatchObject({ name, description });
  });

  it('B1.1 · doğrulama hatasında backend açıklamasını korur', async () => {
    // Verilen
    const detail = 'Kategori bulunamadı.';
    request.mockResolvedValueOnce(Response.json({ code: ErrorCodes.ValidationFailed, detail }, { status: 400 }));
    // Ne zaman
    const result = send({ ...input, categoryId: 9999 });
    // O zaman
    await expect(result).rejects.toMatchObject({ status: 400, problem: { detail } });
  });

  it('B1.1 · sunucunun alan hatalarını korur', async () => {
    // Verilen
    const errors = { price: ['Geçersiz fiyat'] };
    request.mockResolvedValueOnce(Response.json({ code: ErrorCodes.ValidationFailed, errors }, { status: 400 }));
    // Ne zaman
    const result = send(input);
    // O zaman
    await expect(result).rejects.toMatchObject({ problem: { errors } });
  });

  it('B1.3 · boş Türkçe adı reddeder', async () => {
    // Verilen
    const name = { ...input.name, tr: '  ' };
    // Ne zaman
    const result = send({ ...input, name });
    // O zaman
    await expect(result).rejects.toThrow('name');
    expect(request).not.toHaveBeenCalled();
  });

  it.each(['tr', 'en', 'zh'])('B1.3 · %s adında 100 karakteri aşmayı engeller', async lang => {
    // Verilen
    const name = { ...input.name, [lang]: 'a'.repeat(101) };
    // Ne zaman
    const result = send({ ...input, name });
    // O zaman
    await expect(result).rejects.toThrow('name');
    expect(request).not.toHaveBeenCalled();
  });

  it.each(['tr', 'en', 'zh'])('B1.3 · %s açıklamasında 500 karakteri aşmayı engeller', async lang => {
    // Verilen
    const description = { ...input.description, [lang]: 'a'.repeat(501) };
    // Ne zaman
    const result = send({ ...input, description });
    // O zaman
    await expect(result).rejects.toThrow('description');
    expect(request).not.toHaveBeenCalled();
  });
});

describe.each([{ method: 'GET', send: () => getProducts() }, ...writes])('B5.4 · $method', ({ send }) => {
  it.each([
    [400, ErrorCodes.ValidationFailed],
    [401, undefined],
    [403, ErrorCodes.ForbiddenRole],
    [404, ErrorCodes.NotFound],
    [500, undefined],
  ] as const)('B1.2 · HTTP %i hatasını iletir', async (status, code) => {
    // Verilen
    request.mockResolvedValueOnce(Response.json({ code }, { status }));
    // Ne zaman
    const result = send(input);
    // O zaman
    await expect(result).rejects.toBeInstanceOf(ApiError);
    await expect(result).rejects.toMatchObject({ status, code });
  });

  it('B5.4 · bağlantı kesildiğinde NetworkError iletir', async () => {
    // Verilen
    request.mockRejectedValueOnce(new TypeError('Failed to fetch'));
    // Ne zaman
    const result = send(input);
    // O zaman
    await expect(result).rejects.toBeInstanceOf(NetworkError);
  });
});
