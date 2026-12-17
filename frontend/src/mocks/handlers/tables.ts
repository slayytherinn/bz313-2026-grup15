// Sahte API: masalar ve QR (docs/CONTRACT.md Bölüm 5.3 ve 5.4).
import { http, HttpResponse } from 'msw';
import type { Table } from '../../shared/contract';
import { TABLE_7_QR_KEY, tableSummaries } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });
const validNo = (no: number | undefined) => Number.isInteger(no) && no! >= 1 && no! <= 999;

/** Masaları aklında tutar; masa değiştiren her test kendi kopyasını oluşturur. */
export function createTableHandlers() {
  let tables: Table[] = tableSummaries;
  let renewals = 0;
  const find = (id: unknown) => tables.find((table) => table.id === Number(id));
  const qr = ({ id, no }: Table) => {
    const key = renewals === 0 && id === 7 ? TABLE_7_QR_KEY : `ornek-anahtar-${id}-${renewals}`;
    return HttpResponse.json({ tableNo: no, qrUrl: `https://kroren.example/masa/${key}` });
  };

  return [
    http.get('/api/tables', () => HttpResponse.json(tables)),

    http.post('/api/tables', async ({ request }) => {
      const { no } = (await request.json()) as { no?: number };
      if (!validNo(no)) return problem(400, 'VALIDATION_FAILED');
      if (tables.some((table) => table.no === no)) return problem(409, 'DUPLICATE_VALUE');
      const added: Table = { ...tableSummaries[0], id: 100 + tables.length, no: no! };
      tables = [...tables, added].sort((a, b) => a.no - b.no);
      return HttpResponse.json(added, { status: 201 });
    }),

    http.put('/api/tables/:id', async ({ params, request }) => {
      const old = find(params.id);
      if (!old) return problem(404, 'NOT_FOUND');
      const changes = (await request.json()) as Partial<Pick<Table, 'no' | 'isActive'>>;
      if (changes.no !== undefined && !validNo(changes.no)) return problem(400, 'VALIDATION_FAILED');
      if (tables.some((table) => table !== old && table.no === changes.no)) return problem(409, 'DUPLICATE_VALUE');
      if (changes.isActive === false && old.openBillId !== null) return problem(409, 'TABLE_HAS_OPEN_BILL');
      const updated = { ...old, ...changes };
      tables = tables.map((table) => (table === old ? updated : table)).sort((a, b) => a.no - b.no);
      return HttpResponse.json(updated);
    }),

    http.get('/api/tables/:id/qr', ({ params }) => {
      const table = find(params.id);
      return table ? qr(table) : problem(404, 'NOT_FOUND');
    }),

    http.post('/api/tables/:id/qr', ({ params }) => {
      const table = find(params.id);
      if (!table) return problem(404, 'NOT_FOUND');
      renewals += 1;
      return qr(table);
    }),
  ];
}

export const tableHandlers = createTableHandlers();
