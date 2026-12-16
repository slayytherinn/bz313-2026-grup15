// Sahte API: adisyonlar ve ödeme kaydı (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import type { Bill, Payment } from '../../shared/contract';
import { openBill } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });

/** Ödemeleri aklında tutar; ödeme kaydeden her test kendi kopyasını oluşturur. */
export function createBillHandlers() {
  let bill: Bill = openBill;
  const replies = new Map<string, { payment: Payment; bill: Bill }>();

  return [
    http.get('/api/bills/:id', ({ params }) =>
      Number(params.id) === bill.id ? HttpResponse.json(bill) : problem(404, 'NOT_FOUND'),
    ),

    http.post('/api/bills/:id/payments', async ({ params, request }) => {
      const key = request.headers.get('Idempotency-Key');
      const { method, amount } = (await request.json()) as Pick<Payment, 'method' | 'amount'>;
      if (Number(params.id) !== bill.id) return problem(404, 'NOT_FOUND');
      if (!key || !(amount > 0)) return problem(400, 'VALIDATION_FAILED');
      if (replies.has(key)) return HttpResponse.json(replies.get(key), { status: 201 });
      if (bill.status === 'Closed') return problem(409, 'BILL_CLOSED');
      if (amount > bill.remaining) return problem(409, 'AMOUNT_EXCEEDS_REMAINING');

      const payment: Payment = {
        ...openBill.payments[0], id: 7001 + bill.payments.length, method, amount, recordedAt: new Date().toISOString(),
      };
      const remaining = bill.remaining - amount;
      bill = {
        ...bill, payments: [...bill.payments, payment], paid: bill.paid + amount, remaining,
        status: remaining === 0 ? 'Closed' : 'Open', closedAt: remaining === 0 ? payment.recordedAt : null,
      };
      replies.set(key, { payment, bill });
      return HttpResponse.json({ payment, bill }, { status: 201 });
    }),
  ];
}

export const billHandlers = createBillHandlers();
