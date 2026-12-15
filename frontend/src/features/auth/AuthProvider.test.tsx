import { act, renderHook, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import type { ReactNode } from 'react';
import { MOCK_PASSWORD } from '../../mocks/data';
import { server } from '../../mocks/server';
import { apiRequest } from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { AuthProvider, ScreenAccessError, useAuth } from './AuthProvider';
import { loadSession, saveSession } from './session';

const wrapper = ({ children }: { children: ReactNode }) => <AuthProvider>{children}</AuthProvider>;
const renderAuth = () => renderHook(() => useAuth(), { wrapper }).result;

function storeSession(accessToken: string, expiresInMs = 60 * 60 * 1000) {
  saveSession({
    accessToken,
    expiresAt: new Date(Date.now() + expiresInMs).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
}

describe('Personel oturumu (H14)', () => {
  afterEach(() => sessionStorage.clear());

  it('H14 · Doğru bilgilerle giriş yapılınca oturum açılır ve saklanır', async () => {
    // Verilen: giriş yapılmamış
    const auth = renderAuth();

    // Ne zaman: kasiyer doğru bilgilerle girer
    await act(() => auth.current.login('kasa1', MOCK_PASSWORD));

    // O zaman: oturum açılır ve saklanır
    expect(auth.current.status).toBe('signedIn');
    expect(auth.current.user?.role).toBe('Cashier');
    expect(loadSession()?.accessToken).toBe('mock-token-2');
  });

  it('H14 · Yanlış parolada INVALID_CREDENTIALS hatası gelir, oturum açılmaz', async () => {
    // Verilen: giriş yapılmamış
    const auth = renderAuth();

    // Ne zaman: yanlış parola girilir
    const error = await auth.current.login('kasa1', 'yanlis-parola').catch((e: unknown) => e);

    // O zaman: hata kodu gelir, oturum açılmaz
    expect(isApiError(error, 'INVALID_CREDENTIALS')).toBe(true);
    expect(auth.current.status).toBe('signedOut');
  });

  it('H14 · Fiş programı hesabıyla giriş reddedilir, oturum saklanmaz', async () => {
    // Verilen: giriş yapılmamış
    const auth = renderAuth();

    // Ne zaman: fiş programının hesabıyla girilir
    // O zaman: giriş reddedilir, oturum saklanmaz
    await expect(auth.current.login('yazici', MOCK_PASSWORD)).rejects.toBeInstanceOf(ScreenAccessError);
    expect(auth.current.status).toBe('signedOut');
    expect(loadSession()).toBeNull();
  });

  it('H14 · Sayfa yenilenince saklı oturum /api/auth/me ile doğrulanıp sürdürülür', async () => {
    // Verilen: saklı, geçerli bir oturum
    storeSession('mock-token-2');

    // Ne zaman: sayfa yenilenir
    const auth = renderAuth();

    // O zaman: önce doğrulanır, sonra oturum sürer
    expect(auth.current.status).toBe('checking');
    await waitFor(() => expect(auth.current.status).toBe('signedIn'));
    expect(auth.current.user?.fullName).toBe('Ayşe Kaya');
  });

  it('H14 · Sunucu saklı token\'ı tanımazsa (401) oturum kapanır ve silinir', async () => {
    // Verilen: sunucunun tanımadığı saklı bir token
    storeSession('gecersiz-token');

    // Ne zaman: sayfa yenilenir
    const auth = renderAuth();

    // O zaman: oturum kapanır ve silinir
    await waitFor(() => expect(auth.current.status).toBe('signedOut'));
    expect(loadSession()).toBeNull();
  });

  it('H14 · Süresi geçmiş saklı oturum kullanılmaz', () => {
    // Verilen: süresi geçmiş saklı bir oturum
    storeSession('mock-token-2', -1000);

    // Ne zaman: sayfa yenilenir
    // O zaman: oturum kapalıdır
    expect(renderAuth().current.status).toBe('signedOut');
  });

  it('H14 · Giriş sonrası bir istek 401 dönerse (token süresi doldu) oturum kapanır', async () => {
    // Verilen: giriş yapılmış
    const auth = renderAuth();
    await act(() => auth.current.login('kasa1', MOCK_PASSWORD));

    // Ne zaman: sunucu token'ı artık kabul etmez
    server.use(http.get('/api/auth/me', () => HttpResponse.json({ status: 401 }, { status: 401 })));
    await act(() => apiRequest('/auth/me').catch(() => undefined));

    // O zaman: oturum kapanır ve silinir
    expect(auth.current.status).toBe('signedOut');
    expect(loadSession()).toBeNull();
  });

  it('H14 · Eski oturumdan kalan bir istek 401 dönerse yeni oturum kapanmaz', async () => {
    // Verilen: kasiyer giriş yapmış ve yavaş bir isteği yolda
    let reply!: () => void;
    server.use(http.get('/api/yavas', () => new Promise<Response>((r) => (reply = () => r(HttpResponse.json({}, { status: 401 }))))));
    const auth = renderAuth();
    await act(() => auth.current.login('kasa1', MOCK_PASSWORD));
    const old = apiRequest('/yavas').catch(() => undefined);
    await waitFor(() => expect(reply).toBeDefined());

    // Ne zaman: kasiyer çıkar, yönetici girer; sonra eski istek 401 döner
    act(() => auth.current.logout());
    await act(() => auth.current.login('yonetici', MOCK_PASSWORD));
    reply();
    await act(() => old);

    // O zaman: yöneticinin oturumu açık kalır
    expect(auth.current.status).toBe('signedIn');
    expect(loadSession()?.accessToken).toBe('mock-token-1');
  });

  it('H14 · Çıkış yapınca oturum kapanır ve silinir', async () => {
    // Verilen: kasiyer giriş yapmış
    const auth = renderAuth();
    await act(() => auth.current.login('kasa1', MOCK_PASSWORD));

    // Ne zaman: çıkış yapar
    act(() => auth.current.logout());

    // O zaman: oturum kapanır ve silinir
    expect(auth.current.status).toBe('signedOut');
    expect(loadSession()).toBeNull();
  });
});
