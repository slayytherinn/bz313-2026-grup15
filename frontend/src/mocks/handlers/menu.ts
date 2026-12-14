import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY } from '../data';

export const menuHandlers = [
  http.post('/api/public/sessions', async ({ request }) => {
    const { qrKey } = (await request.json()) as {
      qrKey: string;
    };

    if (qrKey !== TABLE_7_QR_KEY) {
      return HttpResponse.json(
        {
          status: 404,
          title: 'Masa bulunamadı.',
          code: 'TABLE_NOT_FOUND',
        },
        { status: 404 },
      );
    }

    return HttpResponse.json({
      tableSessionToken: 'mock-table-token-7',
      tableId: 7,
      tableNo: 7,
      expiresAt: new Date(
        Date.now() + 3 * 60 * 60 * 1000
      ).toISOString(),
    });
  }),
];
