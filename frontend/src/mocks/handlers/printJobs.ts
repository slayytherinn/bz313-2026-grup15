// Sahte API: basılamayan fişler ve yeniden basma (docs/CONTRACT.md Bölüm 8.2).
import { http, HttpResponse } from 'msw';

export const printJobHandlers = [
  http.get('/api/print-jobs/failed', () => HttpResponse.json([])),
  http.post('/api/print-jobs/:id/retry', () => new HttpResponse(null, { status: 200 })),
];
