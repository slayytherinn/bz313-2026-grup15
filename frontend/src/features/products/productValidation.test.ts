import { describe, expect, it } from 'vitest';
import { validatePrice, validateProduct } from './productValidation';

const product = { name: { tr: 'Mantı' }, price: 180 };

it.each(['', '   ', -50, 0, null, undefined])('H8 AC2 · boş veya pozitif olmayan fiyatı reddeder (%j)', value => {
  // Verilen
  const input = { ...product, price: value };
  // Ne zaman
  const validate = () => validateProduct(input);
  // O zaman
  expect(validate).toThrow(/^price$/);
});

it.each([NaN, Infinity, -Infinity, '12.50', '12TL', 'abc', 0.009, 1.005, 99999.991, 100000])(
  'B1.3 · geçersiz fiyatı dönüştürmeden reddeder (%s)',
  value => {
    // Verilen
    const price = value;
    // Ne zaman
    const validate = () => validatePrice(price);
    // O zaman
    expect(validate).toThrow(/^price$/);
  },
);

it.each([0.01, 0.29, 1, 1.5, 99999.99])('B1.3 · geçerli fiyatı aynen korur (%s)', price => {
  // Verilen
  const input = { ...product, price };
  // Ne zaman
  const result = validateProduct(input);
  // O zaman
  expect(result.price).toBe(price);
});

it.each(['', '  ', '\t\n'])('B1.3 · çeviri olsa da boş Türkçe adı reddeder (%j)', tr => {
  // Verilen
  const name = { tr, en: 'Soup', zh: '汤' };
  // Ne zaman
  const validate = () => validateProduct({ ...product, name });
  // O zaman
  expect(validate).toThrow(/^name$/);
});

it('B1.3 · Türkçe adın çevresindeki boşlukları sınır kontrolünden önce temizler', () => {
  // Verilen
  const tr = 'ü'.repeat(100);
  const name = { tr: `  ${tr}  ` };
  // Ne zaman
  const result = validateProduct({ ...product, name });
  // O zaman
  expect(result.name.tr).toBe(tr);
});

it('B1 · diğer dillerde ad ve açıklama girilmesini zorunlu tutmaz', () => {
  // Verilen
  const name = { tr: 'Çay', en: '', zh: '' };
  // Ne zaman
  const result = validateProduct({ ...product, name });
  // O zaman
  expect(result.name).toEqual(name);
});

describe.each(['tr', 'en', 'zh'])('B1.3 · %s', lang => {
  it('100 karakterlik adı kabul eder', () => {
    // Verilen
    const name = { ...product.name, [lang]: '茶'.repeat(100) };
    // Ne zaman
    const result = validateProduct({ ...product, name });
    // O zaman
    expect(result.name).toEqual(name);
  });

  it('101 karakterlik adı reddeder', () => {
    // Verilen
    const name = { ...product.name, [lang]: '茶'.repeat(101) };
    // Ne zaman
    const validate = () => validateProduct({ ...product, name });
    // O zaman
    expect(validate).toThrow(/^name$/);
  });

  it('500 karakterlik açıklamayı kabul eder', () => {
    // Verilen
    const description = { tr: 'Çay', [lang]: '茶'.repeat(500) };
    // Ne zaman
    const validate = () => validateProduct({ ...product, description });
    // O zaman
    expect(validate).not.toThrow();
  });

  it('501 karakterlik açıklamayı reddeder', () => {
    // Verilen
    const description = { tr: 'Çay', [lang]: '茶'.repeat(501) };
    // Ne zaman
    const validate = () => validateProduct({ ...product, description });
    // O zaman
    expect(validate).toThrow(/^description$/);
  });
});

it.each([-2147483648, 2147483647])('B1 · kategori kimliği int sınırında geçerlidir (%s)', categoryId => {
  // Verilen
  const input = { ...product, categoryId };
  // Ne zaman
  const validate = () => validateProduct(input);
  // O zaman
  expect(validate).not.toThrow();
});

it.each([-2147483649, 2147483648, 1.5, NaN, Infinity])('B1 · int olmayan kategori kimliğini reddeder (%s)', categoryId => {
  // Verilen
  const input = { ...product, categoryId };
  // Ne zaman
  const validate = () => validateProduct(input);
  // O zaman
  expect(validate).toThrow(/^categoryId$/);
});
