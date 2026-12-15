// Ön yüzdeki yanıt tiplerinin alan adlarının arka uçtakilerle aynı kaldığını denetler.
// TypeScript tipleri çalışırken görünmediği için her tipin alanları aşağıda bir anahtar
// listesiyle yazılır; `satisfies` bu listenin tiple birebir aynı olmasını derlemede zorlar.
import orderContractsCs from '../../../../backend/src/Kroren.Api/Features/Orders/OrderContracts.cs?raw';
import type { IngredientRef, Order, OrderItem, StaffRef } from './models';

/** `public record Ad(Tür A, Tür B);` kayıtlarını { Ad: ['a', 'b'] } olarak çıkarır (camelCase). */
function parseCsRecords(source: string): Record<string, string[]> {
  const result: Record<string, string[]> = {};
  for (const match of source.matchAll(/public record (\w+)\(([\s\S]*?)\);/g)) {
    result[match[1]] = match[2]
      .split(',')
      .map((parameter) => parameter.trim().split(/\s+/).pop() ?? '')
      .map((name) => name.charAt(0).toLowerCase() + name.slice(1));
  }
  return result;
}

type Keys<T> = Record<keyof T, true>;

const orderKeys = {
  id: true, tableNo: true, billId: true, status: true, createdAt: true, decidedAt: true,
  decidedBy: true, rejectReason: true, cancelledAt: true, cancelledBy: true,
  customerNote: true, printStatus: true, items: true, total: true,
} satisfies Keys<Order>;

const orderItemKeys = {
  id: true, productId: true, productName: true, billId: true, unitPrice: true,
  quantity: true, lineTotal: true, isCancelled: true, removedIngredients: true,
} satisfies Keys<OrderItem>;

const ingredientRefKeys = { id: true, name: true } satisfies Keys<IngredientRef>;
const staffRefKeys = { id: true, fullName: true } satisfies Keys<StaffRef>;

describe('Sözleşme · yanıt nesnelerinin alanları arka uçla aynı', () => {
  const records = parseCsRecords(orderContractsCs);

  it.each([
    ['Order', 'OrderDto', orderKeys],
    ['OrderItem', 'OrderItemDto', orderItemKeys],
    ['IngredientRef', 'IngredientRefDto', ingredientRefKeys],
    ['StaffRef', 'StaffRefDto', staffRefKeys],
  ])('%s alanları %s ile aynı adlarla ve aynı sırada', (_name, record, keys) => {
    // Verilen: arka uçtaki kayıt ve ön yüzdeki tip
    // O zaman: alan adları ve sırası birebir aynı
    expect(records[record]).toBeDefined();
    expect(Object.keys(keys)).toEqual(records[record]);
  });
});
