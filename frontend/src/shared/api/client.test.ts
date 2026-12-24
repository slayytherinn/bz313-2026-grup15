import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { MOCK_PASSWORD } from '../../mocks/data';
import { apiRequest, newIdempotencyKey, setTokenProvider, setUnauthorizedHandler } from './client';
import { ApiError, isApiError } from './problem';

describe('API istemcisi', () => {
  afterEach(() => {
    setTokenProvider(() => null);
    setUnauthorizedHandler(() => {});
  });

  it('Sözleşme B1.1 · Hata yanıtı ApiError olur ve code alanını taşır', async () => {
    // Verilen: yanlış parola
    // Ne zaman: giriş isteği gönderilir
    const request = apiRequest('/auth/login', {
      method: 'POST',
      body: { username: 'kasa1', password: 'yanlis-parola' },
    });

    // O zaman: 401 ve INVALID_CREDENTIALS kodu gelir
    await expect(request).rejects.toBeInstanceOf(ApiError);
    await request.catch((error: unknown) => {
      expect(isApiError(error, 'INVALID_CREDENTIALS')).toBe(true);
      expect((error as ApiError).status).toBe(401);
    });
  });

  it('Sözleşme B1 · Başarılı yanıt JSON olarak döner', async () => {
    // Verilen: doğru kullanıcı adı ve parola
    // Ne zaman: giriş isteği gönderilir
    const result = await apiRequest<{ user: { role: string } }>('/auth/login', {
      method: 'POST',
      body: { username: 'kasa1', password: MOCK_PASSWORD },
    });

    // O zaman: kullanıcı rolü gelir
    expect(result.user.role).toBe('Cashier');
  });

  it('Sözleşme B1 · Token ve Idempotency-Key başlıkları gönderilir', async () => {
    // Verilen: giriş yapılmış ve bir işlem anahtarı üretilmiş
    let headers: Headers | undefined;
    server.use(
      http.post('/api/bills/310/payments', ({ request }) => {
        headers = request.headers;
        return HttpResponse.json({}, { status: 201 });
      }),
    );
    setTokenProvider(() => 'ornek-token');
    const key = newIdempotencyKey();

    // Ne zaman: ödeme isteği gönderilir
    await apiRequest('/bills/310/payments', {
      method: 'POST',
      body: { method: 'Cash', amount: 100.0 },
      idempotencyKey: key,
    });

    // O zaman: iki başlık da istekte bulunur
    expect(headers?.get('Authorization')).toBe('Bearer ornek-token');
    expect(headers?.get('Idempotency-Key')).toBe(key);
  });

  it('Sözleşme B1 · Her işlem için farklı Idempotency-Key üretilir', () => {
    // Verilen: iki ayrı işlem
    // Ne zaman: her biri için anahtar üretilir
    // O zaman: anahtarlar farklıdır
    expect(newIdempotencyKey()).not.toBe(newIdempotencyKey());
  });

  describe('http ile açılan sayfa (telefondan bilgisayarın IP adresi)', () => {
    // Tarayıcı randomUUID'yi yalnızca https ve localhost'ta verir; getRandomValues her yerde vardır.
    beforeEach(() => {
      const { crypto } = globalThis;
      vi.stubGlobal('crypto', { getRandomValues: (bytes: Uint8Array<ArrayBuffer>) => crypto.getRandomValues(bytes) });
    });
    afterEach(() => vi.unstubAllGlobals());

    it('Sözleşme B1 · Idempotency-Key yine UUID biçiminde üretilir', () => {
      // Verilen: randomUUID yok
      // Ne zaman: anahtar üretilir
      const key = newIdempotencyKey();

      // O zaman: rastgele UUID (sürüm 4) biçimindedir
      expect(key).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    });

    it('Sözleşme B1 · Her işlem için yine farklı Idempotency-Key üretilir', () => {
      // Verilen: randomUUID yok, iki ayrı işlem
      // Ne zaman: her biri için anahtar üretilir
      // O zaman: anahtarlar farklıdır
      expect(newIdempotencyKey()).not.toBe(newIdempotencyKey());
    });
  });

  it('H14 · Token ile gönderilen istek 401 dönerse oturum kapatma bildirimi yapılır', async () => {
    // Verilen: süresi dolmuş bir token
    const notified: string[] = [];
    setUnauthorizedHandler((token) => notified.push(token));
    setTokenProvider(() => 'suresi-dolmus-token');

    // Ne zaman: korunan bir uç nokta çağrılır
    await apiRequest('/auth/me').catch(() => undefined);

    // O zaman: reddedilen token'la bir kez bildirim yapılır
    expect(notified).toEqual(['suresi-dolmus-token']);
  });

  it('H14 · Yanlış parolayla giriş 401 dönse de oturum kapatma bildirimi yapılmaz', async () => {
    // Verilen: henüz giriş yapılmamış (token yok)
    let notified = 0;
    setUnauthorizedHandler(() => notified++);

    // Ne zaman: yanlış parolayla giriş denenir
    await apiRequest('/auth/login', {
      method: 'POST',
      body: { username: 'kasa1', password: 'yanlis-parola' },
    }).catch(() => undefined);

    // O zaman: bildirim yapılmaz (giriş ekranı kendi mesajını gösterir)
    expect(notified).toBe(0);
  });
});
