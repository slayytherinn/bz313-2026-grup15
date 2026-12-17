// Sahte API: kasa siparişleri (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import type { Order } from '../../shared/contract';
import { orderHistory, pendingOrder } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });

interface EditRequest {
  items: { orderItemId: number; quantity: number }[];
  reason: string;
}

/** Düzeltilmiş sipariş; satır iptalinde adet değişmez, satır işaretlenir (Bölüm 4, madde 10). */
function edited(order: Order, changes: EditRequest['items']): Order {
  const items = order.items.map((item) => {
    const quantity = changes.find((change) => change.orderItemId === item.id)?.quantity ?? item.quantity;
    if (quantity === 0) return { ...item, isCancelled: true };
    return { ...item, quantity, lineTotal: item.unitPrice * quantity };
  });
  const total = items.filter((item) => !item.isCancelled).reduce((sum, item) => sum + item.lineTotal, 0);
  return { ...order, items, total };
}

/** Düzeltmeyi aklında tutar; sipariş düzelten her test kendi kopyasını oluşturur. */
export function createOrderHandlers() {
  let order: Order = pendingOrder;

  return [
    http.get('/api/orders', ({ request }) => {
      const asked = new URL(request.url).searchParams;
      const matches = (name: string, value: string | number) => !asked.has(name) || asked.get(name) === String(value);
      const found = matches('status', order.status) && matches('date', '2026-12-05') && matches('tableNo', order.tableNo);
      return HttpResponse.json(found ? [order] : []);
    }),

    http.post('/api/orders/:id/approve', ({ params }) => {
      if (Number(params.id) !== order.id) {
        return problem(404, 'NOT_FOUND');
      }
      return HttpResponse.json({ ...order, status: 'Approved', printStatus: 'Pending' });
    }),

    http.post('/api/orders/:id/reject', async ({ params, request }) => {
      if (Number(params.id) !== order.id) {
        return problem(404, 'NOT_FOUND');
      }
      const { reason } = (await request.json()) as { reason: string };
      return HttpResponse.json({ ...order, status: 'Rejected', rejectReason: reason });
    }),

    http.get('/api/orders/:id/history', ({ params }) =>
      Number(params.id) === order.id ? HttpResponse.json(orderHistory) : problem(404, 'NOT_FOUND'),
    ),

    http.put('/api/orders/:id/items', async ({ params, request }) => {
      if (Number(params.id) !== order.id) return problem(404, 'NOT_FOUND');
      const { items, reason } = (await request.json()) as EditRequest;
      const next = edited(order, items);
      if (items.length === 0 || reason.trim().length < 3 || next.items.every((item) => item.isCancelled)) {
        return problem(400, 'VALIDATION_FAILED');
      }
      order = next;
      return HttpResponse.json(order);
    }),
  ];
}

export const orderHandlers = createOrderHandlers();
