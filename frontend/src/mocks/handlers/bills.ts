// Sahte API: adisyonlar ve ödeme kaydı (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import type { Bill, Payment, PaymentItem } from '../../shared/contract';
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
  ];
}

export const billHandlers = createBillHandlers();
