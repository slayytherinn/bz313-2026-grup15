// Sahte API: adisyonlar ve ödeme kaydı (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import type { Bill, BillItem, Payment, PaymentItem } from '../../shared/contract';
import { openBill } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });

/** Seçilen satırların tutarı; satır yoksa ya da ödenmemiş adet yetmiyorsa null (Bölüm 4, madde 41). */
function itemsAmount(bill: Bill, items: PaymentItem[]): number | null {
  let amount = 0;
  for (const { orderItemId, quantity } of items) {
    const line = bill.items.find((item) => item.orderItemId === orderItemId);
    if (!line || quantity > line.quantity - line.paidQuantity) return null;
    amount += line.unitPrice * quantity;
  }
  return amount;
}

/** Sözleşmedeki örnek onay PIN'i (Bölüm 5.3); gerçek PIN değildir. */
const APPROVAL_PIN = '1234';

/** Yönetici PIN göndermez; kasiyerin gönderdiği PIN doğru olmalıdır (Bölüm 4, madde 38). */
const approved = (request: Request, pin?: string) =>
  request.headers.get('Authorization') === 'Bearer mock-token-1' || pin === APPROVAL_PIN;

const cancelled = (payment: Payment, cancelReason: string): Payment => ({
  ...payment, cancelReason, cancelledAt: new Date().toISOString(), cancelledBy: payment.recordedBy,
  cancelApprovedBy: { id: 1, fullName: 'Yönetici' },
});

interface ChangeRequest {
  reason: string;
  approvalPin?: string;
  payments: Pick<Payment, 'method' | 'amount'>[];
}

/** Ödemeleri aklında tutar; ödeme kaydeden her test kendi kopyasını oluşturur. */
export function createBillHandlers() {
  let bill: Bill = openBill;
  const replies = new Map<string, { payment: Payment; bill: Bill }>();

  return [
    http.get('/api/bills/:id', ({ params }) =>
      Number(params.id) === bill.id ? HttpResponse.json(bill) : problem(404, 'NOT_FOUND'),
    ),

    http.post('/api/bills/:id/payment-quote', async ({ request }) => {
      const { items } = (await request.json()) as { items: PaymentItem[] };
      if (items.length === 0) return problem(400, 'VALIDATION_FAILED');
      if (bill.status === 'Closed') return problem(409, 'BILL_CLOSED');
      const amount = itemsAmount(bill, items);
      return amount === null ? problem(409, 'ORDER_ITEM_NOT_PAYABLE') : HttpResponse.json({ amount });
    }),

    http.post('/api/bills/:id/payments', async ({ params, request }) => {
      const key = request.headers.get('Idempotency-Key');
      const { method, items = [], ...body } = (await request.json()) as Partial<Payment> & Pick<Payment, 'method'>;
      if (Number(params.id) !== bill.id) return problem(404, 'NOT_FOUND');
      const bothOrNeither = (items.length === 0) === (body.amount === undefined);
      if (!key || bothOrNeither || body.amount! <= 0) return problem(400, 'VALIDATION_FAILED');
      if (replies.has(key)) return HttpResponse.json(replies.get(key), { status: 201 });
      if (bill.status === 'Closed') return problem(409, 'BILL_CLOSED');
      const amount = body.amount ?? itemsAmount(bill, items);
      if (amount === null) return problem(409, 'ORDER_ITEM_NOT_PAYABLE');
      if (amount > bill.remaining) return problem(409, 'AMOUNT_EXCEEDS_REMAINING');

      const payment: Payment = {
        ...openBill.payments[0], id: 7001 + bill.payments.length, method, amount, items,
        recordedAt: new Date().toISOString(),
      };
      const remaining = bill.remaining - amount;
      bill = {
        ...bill,
        items: bill.items.map((line) => ({
          ...line,
          paidQuantity: line.paidQuantity + (items.find((i) => i.orderItemId === line.orderItemId)?.quantity ?? 0),
        })),
        payments: [...bill.payments, payment], paid: bill.paid + amount, remaining,
        status: remaining === 0 ? 'Closed' : 'Open', closedAt: remaining === 0 ? payment.recordedAt : null,
      };
      replies.set(key, { payment, bill });
      return HttpResponse.json({ payment, bill }, { status: 201 });
    }),

    http.post('/api/bills/:id/transfer', async ({ params, request }) => {
      const { targetTableId, items, allItems } = (await request.json()) as {
        targetTableId: number; items?: PaymentItem[]; allItems?: boolean;
      };
      if (Number(params.id) !== bill.id) return problem(404, 'NOT_FOUND');
      if (!allItems === !items?.length || targetTableId === bill.tableNo) return problem(400, 'VALIDATION_FAILED');
      if (bill.status === 'Closed') return problem(409, 'BILL_CLOSED');
      if (bill.pendingOrders.length > 0) return problem(409, 'BILL_HAS_PENDING_ORDERS');
      if (bill.payments.some((p) => p.cancelledAt === null)) return problem(409, 'BILL_HAS_PAYMENTS');

      const moved = (line: BillItem) =>
        allItems ? line.quantity : (items!.find((i) => i.orderItemId === line.orderItemId)?.quantity ?? 0);
      if (bill.items.some((line) => moved(line) > line.quantity)) return problem(409, 'ORDER_ITEM_NOT_TRANSFERABLE');
      const take = (quantityOf: (line: BillItem) => number) => bill.items
        .map((line) => ({ ...line, quantity: quantityOf(line), lineTotal: line.unitPrice * quantityOf(line) }))
        .filter((line) => line.quantity > 0);
      const totals = (lines: BillItem[]) => {
        const total = lines.reduce((sum, line) => sum + line.lineTotal, 0);
        return { items: lines, total, paid: 0, remaining: total };
      };

      const targetBill: Bill = {
        ...bill, id: 311, tableNo: targetTableId, payments: [],
        ...totals(take(moved).map((line) => ({ ...line, transferredFromTableNo: bill.tableNo }))),
      };
      const left = take((line) => line.quantity - moved(line));
      bill = {
        ...bill, ...totals(left), status: left.length === 0 ? 'Closed' : 'Open',
        closedAt: left.length === 0 ? new Date().toISOString() : null,
      };
      return HttpResponse.json({ sourceBill: bill, targetBill });
    }),

    http.post('/api/payments/:id/cancel', async ({ params, request }) => {
      const { reason, approvalPin } = (await request.json()) as ChangeRequest;
      if (!approved(request, approvalPin)) return problem(403, 'INVALID_APPROVAL_PIN');
      const old = bill.payments.find((p) => p.id === Number(params.id));
      if (!old) return problem(404, 'NOT_FOUND');
      if (old.cancelledAt) return problem(409, 'PAYMENT_ALREADY_CANCELLED');

      const payment = cancelled(old, reason);
      bill = {
        ...bill, payments: bill.payments.map((p) => (p === old ? payment : p)),
        items: bill.items.map((line) => ({
          ...line,
          paidQuantity: line.paidQuantity - (old.items.find((i) => i.orderItemId === line.orderItemId)?.quantity ?? 0),
        })),
        paid: bill.paid - old.amount, remaining: bill.remaining + old.amount, status: 'Open', closedAt: null,
      };
      return HttpResponse.json({ payment, bill });
    }),

    http.post('/api/payments/:id/correct', async ({ params, request }) => {
      const { reason, approvalPin, payments } = (await request.json()) as ChangeRequest;
      if (!request.headers.get('Idempotency-Key')) return problem(400, 'VALIDATION_FAILED');
      if (!approved(request, approvalPin)) return problem(403, 'INVALID_APPROVAL_PIN');
      const old = bill.payments.find((p) => p.id === Number(params.id));
      if (!old) return problem(404, 'NOT_FOUND');
      if (old.cancelledAt) return problem(409, 'PAYMENT_ALREADY_CANCELLED');
      if (payments.reduce((sum, p) => sum + p.amount, 0) !== old.amount) return problem(400, 'VALIDATION_FAILED');

      const cancelledPayment = cancelled(old, reason);
      const newPayments = payments.map((p, index): Payment => ({
        ...old, ...p, id: 7001 + bill.payments.length + index, items: index === 0 ? old.items : [],
        recordedAt: new Date().toISOString(), correctedFromPaymentId: old.id,
      }));
      bill = { ...bill, payments: [...bill.payments.map((p) => (p === old ? cancelledPayment : p)), ...newPayments] };
      return HttpResponse.json({ cancelledPayment, newPayments, bill });
    }),
  ];
}

export const billHandlers = createBillHandlers();
