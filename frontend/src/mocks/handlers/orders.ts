// Sahte API: kasa siparişleri (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import { pendingOrder } from '../data';

export const orderHandlers = [
  http.get('/api/orders', ({ request }) => {
    const status = new URL(request.url).searchParams.get('status');
    return HttpResponse.json(!status || status === pendingOrder.status ? [pendingOrder] : []);
  }),
];
