// Sahte API: kasa siparişleri (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import { pendingOrder } from '../data';

export const orderHandlers = [
  http.get('/api/orders', ({ request }) => {
    const status = new URL(request.url).searchParams.get('status');
    return HttpResponse.json(!status || status === pendingOrder.status ? [pendingOrder] : []);
  }),

  http.post('/api/orders/:id/approve', ({ params }) => {
    if (Number(params.id) !== pendingOrder.id) {
      return HttpResponse.json({ status: 404, code: 'NOT_FOUND' }, { status: 404 });
    }
    return HttpResponse.json({ ...pendingOrder, status: 'Approved', printStatus: 'Pending' });
  }),

  http.post('/api/orders/:id/reject', async ({ params, request }) => {
    if (Number(params.id) !== pendingOrder.id) {
      return HttpResponse.json({ status: 404, code: 'NOT_FOUND' }, { status: 404 });
    }
    const { reason } = (await request.json()) as { reason: string };
    return HttpResponse.json({ ...pendingOrder, status: 'Rejected', rejectReason: reason });
  }),
];
