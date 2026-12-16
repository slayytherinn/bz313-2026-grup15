// Sahte API: adisyonlar (docs/CONTRACT.md Bölüm 5.3).
import { http, HttpResponse } from 'msw';
import { openBill } from '../data';

export const billHandlers = [
  http.get('/api/bills/:id', ({ params }) =>
    Number(params.id) === openBill.id
      ? HttpResponse.json(openBill)
      : HttpResponse.json({ status: 404, code: 'NOT_FOUND' }, { status: 404 }),
  ),
];
