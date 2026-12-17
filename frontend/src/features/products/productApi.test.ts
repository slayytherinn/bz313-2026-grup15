import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract/errorCodes';
import {
  createProduct, getProducts, updateProduct, type AdminProduct, type ProductInput,
} from './productApi';

const input = {
  categoryId: 3,
  name: { tr: 'Mantı', en: 'Dumplings', zh: '饺子' },
  description: { tr: 'Yoğurtlu', en: 'With yogurt', zh: '配酸奶' },
  price: 180.25,
  isFeatured: false,
  allergens: ['gluten'],
} satisfies ProductInput;

const product: AdminProduct = {
  ...input, id: 301, isOnMenu: false, isSoldOut: false, isBundle: false, imageUrl: null,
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

const writes = [
  { method: 'POST', url: '/api/products', send: createProduct },
  { method: 'PUT', url: '/api/products/301', send: (data: ProductInput) => updateProduct(301, data) },
];

describe.each(writes)('B5.4 · $method', ({ method, url, send }) => {
  it('B5.4 · çok dilli alanları ve sayısal fiyatı doğru adrese gönderir', async () => {
    // Verilen
    request.mockResolvedValueOnce(new Response(null, { status: 204 }));
    // Ne zaman
    await send(input);
    // O zaman
    expect(request).toHaveBeenCalledWith(url, expect.objectContaining({ method }));
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toEqual(input);
  });

  it('B5.4 · paket bileşenlerini miktarlarıyla iletir', async () => {
    // Verilen
    const bundleItems = [{ productId: 301, quantity: 1 }, { productId: 201, quantity: 2 }];
    request.mockResolvedValueOnce(new Response(null, { status: 204 }));
    // Ne zaman
    await send({ ...input, isBundle: true, bundleItems });
    // O zaman
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toMatchObject({ isBundle: true, bundleItems });
  });

  it.each([0.01, 0.29, 99999.99])('B1.3 · %s fiyatını değiştirmez', async price => {
    // Verilen
    request.mockResolvedValueOnce(new Response(null, { status: 204 }));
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
    request.mockResolvedValueOnce(new Response(null, { status: 204 }));
    // Ne zaman
    await send({ ...input, name, description });
    // O zaman
    expect(JSON.parse(String(request.mock.calls[0][1]?.body))).toMatchObject({ name, description });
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
