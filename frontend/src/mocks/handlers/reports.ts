// Sahte API: gün sonu raporu ve iptaller (docs/CONTRACT.md Bölüm 5.4).
import { http, HttpResponse } from 'msw';
import { businessDay } from '../../features/reports/day';
import { cancellations, dailyReport } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });

/** Kapatılan günleri aklında tutar; gün kapatan her test kendi kopyasını oluşturur. */
export function createReportHandlers() {
  const closed = new Set<string>();
  const isFuture = (day: string) => day > businessDay(new Date());
  const asked = (request: Request) => new URL(request.url).searchParams.get('date') ?? businessDay(new Date());

  return [
    http.get('/api/reports/daily', ({ request }) => {
      const date = asked(request);
      if (isFuture(date)) return problem(400, 'VALIDATION_FAILED');
      if (!closed.has(date)) return HttpResponse.json({ ...dailyReport, date });
      return HttpResponse.json({
        ...dailyReport, date, isClosed: true, closedAt: '2026-12-05T22:40:00Z', closedBy: { id: 1, fullName: 'Yönetici' },
      });
    }),

    http.post('/api/reports/daily/:date/close', ({ params }) => {
      const date = String(params.date);
      if (isFuture(date)) return problem(400, 'VALIDATION_FAILED');
      if (closed.has(date)) return problem(409, 'DAY_ALREADY_CLOSED');
      closed.add(date);
      return new HttpResponse(null, { status: 201 });
    }),

    http.get('/api/reports/cancellations', ({ request }) => {
      const date = asked(request);
      if (isFuture(date)) return problem(400, 'VALIDATION_FAILED');
      if (date === cancellations.date) return HttpResponse.json(cancellations);
      const totals = {
        orderCount: 0, orderAmount: 0, paymentCount: 0, paymentAmount: 0, correctionCount: 0, correctionAmount: 0,
      };
      return HttpResponse.json({ ...cancellations, date, orders: [], payments: [], totals });
    }),
  ];
}

export const reportHandlers = createReportHandlers();
