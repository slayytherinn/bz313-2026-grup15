// Sahte API: garson çağrıları (docs/CONTRACT.md Bölüm 5.3). Açık çağrı yok.
import { http, HttpResponse } from 'msw';

export const waiterCallHandlers = [
  http.get('/api/waiter-calls', () => HttpResponse.json([])),
  http.post('/api/waiter-calls/:id/close', () => new HttpResponse(null, { status: 200 })),
];
