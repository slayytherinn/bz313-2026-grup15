// Sahte API: personel girişi (docs/CONTRACT.md Bölüm 5.2). Örnek handler;
// diğer özellikler kendi handler dosyalarını bu klasöre ekler ve handlers/index.ts'e yazar.

import { http, HttpResponse } from 'msw';
import { MOCK_PASSWORD, staff } from '../data';

const TOKEN_PREFIX = 'mock-token-';

export const authHandlers = [
  http.post('/api/auth/login', async ({ request }) => {
    const { username, password } = (await request.json()) as { username?: string; password?: string };
    const user = staff.find((s) => s.username === username);
    if (!user || password !== MOCK_PASSWORD) {
      return HttpResponse.json(
        { status: 401, title: 'Kullanıcı adı veya parola hatalı.', code: 'INVALID_CREDENTIALS' },
        { status: 401 },
      );
    }
    return HttpResponse.json({
      accessToken: `${TOKEN_PREFIX}${user.id}`,
      expiresAt: new Date(Date.now() + 12 * 60 * 60 * 1000).toISOString(),
      user,
    });
  }),

  http.get('/api/auth/me', ({ request }) => {
    const token = request.headers.get('Authorization')?.replace('Bearer ', '') ?? '';
    const user = staff.find((s) => token === `${TOKEN_PREFIX}${s.id}`);
    if (!user) {
      return HttpResponse.json({ status: 401, title: 'Giriş yapılmamış.' }, { status: 401 });
    }
    return HttpResponse.json(user);
  }),
];
