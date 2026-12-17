// Ön yüzdeki yanıt tiplerinin alan adlarının arka uçtakilerle aynı kaldığını denetler.
// TypeScript tipleri çalışırken görünmediği için her tipin alanları aşağıda bir anahtar
// listesiyle yazılır; `satisfies` bu listenin tiple birebir aynı olmasını derlemede zorlar.
import orderContractsCs from '../../../../backend/src/Kroren.Api/Features/Orders/OrderContracts.cs?raw';
import billContractsCs from '../../../../backend/src/Kroren.Api/Features/Payments/BillContracts.cs?raw';
import tableMapperCs from '../../../../backend/src/Kroren.Api/Features/Tables/TableMapper.cs?raw';
import type {
  Bill, BillItem, IngredientRef, Order, OrderItem, Payment, PaymentItem, StaffRef, Table,
} from './models';

/** `public record Ad(Tür A, Tür B);` kayıtlarını { Ad: ['a', 'b'] } olarak çıkarır (camelCase). */
function parseCsRecords(source: string): Record<string, string[]> {
  const result: Record<string, string[]> = {};
  for (const match of source.matchAll(/public (?:sealed )?record (\w+)\(([\s\S]*?)\);/g)) {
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

const billKeys = {
  id: true, tableNo: true, status: true, openedAt: true, closedAt: true, items: true,
  pendingOrders: true, payments: true, total: true, paid: true, remaining: true,
} satisfies Keys<Bill>;

const billItemKeys = {
  orderItemId: true, orderId: true, productName: true, unitPrice: true, quantity: true,
  lineTotal: true, paidQuantity: true, transferredFromTableNo: true,
} satisfies Keys<BillItem>;

const paymentKeys = {
  id: true, method: true, amount: true, recordedAt: true, recordedBy: true, items: true,
  correctedFromPaymentId: true, cancelledAt: true, cancelledBy: true, cancelApprovedBy: true,
  cancelReason: true,
} satisfies Keys<Payment>;

const paymentItemKeys = { orderItemId: true, quantity: true } satisfies Keys<PaymentItem>;

const tableKeys = {
  id: true, no: true, status: true, openBillId: true, total: true, remaining: true, hasOpenWaiterCall: true,
  isActive: true,
} satisfies Keys<Table>;

describe('Sözleşme · yanıt nesnelerinin alanları arka uçla aynı', () => {
  const records = {
    ...parseCsRecords(orderContractsCs), ...parseCsRecords(billContractsCs), ...parseCsRecords(tableMapperCs),
  };

  it.each([
    ['Order', 'OrderDto', orderKeys],
    ['OrderItem', 'OrderItemDto', orderItemKeys],
    ['IngredientRef', 'IngredientRefDto', ingredientRefKeys],
    ['StaffRef', 'StaffRefDto', staffRefKeys],
    ['Bill', 'BillDto', billKeys],
    ['BillItem', 'BillItemDto', billItemKeys],
    ['Payment', 'PaymentDto', paymentKeys],
    ['PaymentItem', 'PaymentItemDto', paymentItemKeys],
    ['Table', 'TableDto', tableKeys],
  ])('%s alanları %s ile aynı adlarla ve aynı sırada', (_name, record, keys) => {
    // Verilen: arka uçtaki kayıt
    const backendFields = records[record];

    // Ne zaman: ön yüzdeki tipin alanları çıkarılır
    const frontendFields = Object.keys(keys);

    // O zaman: alan adları ve sırası birebir aynı
    expect(backendFields).toBeDefined();
    expect(frontendFields).toEqual(backendFields);
  });
});
