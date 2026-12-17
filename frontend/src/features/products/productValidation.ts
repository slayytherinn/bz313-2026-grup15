import type { LocalizedText } from '../../shared/i18n/localized';

/** B1 ve B1.3 · JSON fiyatı sayıdır. Fazla basamakları yuvarlayarak kabul etme. */
export function validatePrice(price: unknown): number {
  if (
    typeof price !== 'number' ||
    !Number.isFinite(price) ||
    price < 0.01 ||
    price > 99999.99 ||
    Number(price.toFixed(2)) !== price
  ) {
    throw new RangeError('price');
  }
  return price;
}

function exceedsLimit(text: LocalizedText, limit: number) {
  return Object.values(text).some(value => value !== undefined && value.trim().length > limit);
}

export function validateProduct(input: {
  name: LocalizedText;
  description?: LocalizedText;
  price: unknown;
  categoryId?: number;
}) {
  const { name, description, categoryId } = input;
  const tr = name.tr?.trim();
  if (!tr || exceedsLimit({ ...name, tr }, 100)) {
    throw new RangeError('name');
  }
  if (description && exceedsLimit(description, 500)) {
    throw new RangeError('description');
  }

  // B1 · Kimlikler int. Kategorinin varlığını sunucu doğrular.
  if (categoryId !== undefined && (
    !Number.isInteger(categoryId) || categoryId < -2147483648 || categoryId > 2147483647
  )) {
    throw new RangeError('categoryId');
  }

  return { name: { ...name, tr }, price: validatePrice(input.price) };
}
