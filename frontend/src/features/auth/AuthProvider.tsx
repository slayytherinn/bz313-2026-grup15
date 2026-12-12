// Personel oturumunu bütün uygulamaya sağlar (H14).
// - Giriş: POST /api/auth/login → token sessionStorage'a yazılır.
// - Sayfa yenilenince: saklı token GET /api/auth/me ile doğrulanır.
// - Herhangi bir istek 401 dönerse (token süresi doldu) oturum kapanır; korunan
//   sayfalar kullanıcıyı giriş ekranına gönderir.

import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { apiRequest, setTokenProvider, setUnauthorizedHandler } from '../../shared/api/client';
import { isApiError } from '../../shared/api/problem';
import { canUseScreens } from './access';
import { clearSession, loadSession, saveSession, type LoginResponse, type StaffUser } from './session';

export type AuthStatus = 'checking' | 'signedOut' | 'signedIn';

interface AuthContextValue {
  status: AuthStatus;
  user: StaffUser | null;
  /** Başarısızsa hata fırlatır: ApiError, NetworkError ya da ScreenAccessError. */
  login: (username: string, password: string) => Promise<StaffUser>;
  logout: () => void;
}

/** Ekranlara giriş yetkisi olmayan hesap (fiş programı) giriş yapmaya çalıştı. */
export class ScreenAccessError extends Error {
  constructor() {
    super('Bu hesapla ekranlara giriş yapılamaz.');
    this.name = 'ScreenAccessError';
  }
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [initial] = useState(() => loadSession());
  const tokenRef = useRef<string | null>(initial?.accessToken ?? null);
  const [user, setUser] = useState<StaffUser | null>(initial?.user ?? null);
  const [status, setStatus] = useState<AuthStatus>(initial ? 'checking' : 'signedOut');

  const signOut = useCallback(() => {
    tokenRef.current = null;
    clearSession();
    setUser(null);
    setStatus('signedOut');
  }, []);

  useEffect(() => {
    setTokenProvider(() => tokenRef.current);
    // Yalnızca güncel token reddedildiyse: eski oturumdan kalan bir isteğin 401'i yeni oturumu kapatmaz.
    setUnauthorizedHandler((token) => {
      if (token === tokenRef.current) signOut();
    });
    return () => {
      setTokenProvider(() => null);
      setUnauthorizedHandler(() => {});
    };
  }, [signOut]);

  // Sayfa yenilendiyse saklı token'ı sunucuya doğrulat.
  useEffect(() => {
    if (!initial) return;
    let active = true;
    apiRequest<StaffUser>('/auth/me')
      .then((me) => {
        if (!active) return;
        saveSession({ ...initial, user: me });
        setUser(me);
        setStatus('signedIn');
      })
      .catch((error: unknown) => {
        if (!active) return;
        // 401'de oturum zaten kapatıldı. Sunucuya ulaşılamıyorsa saklı oturumla devam edilir;
        // token geçersizse ilk istekte 401 gelir ve oturum yine kapanır.
        if (!isApiError(error)) setStatus('signedIn');
        else if (error.status !== 401) setStatus('signedIn');
      });
    return () => {
      active = false;
    };
  }, [initial]);

  const login = useCallback(async (username: string, password: string) => {
    const response = await apiRequest<LoginResponse>('/auth/login', {
      method: 'POST',
      body: { username, password },
    });
    if (!canUseScreens(response.user.role)) throw new ScreenAccessError();
    tokenRef.current = response.accessToken;
    saveSession(response);
    setUser(response.user);
    setStatus('signedIn');
    return response.user;
  }, []);

  const value = useMemo(() => ({ status, user, login, logout: signOut }), [status, user, login, signOut]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth, AuthProvider içinde kullanılmalı.');
  return value;
}
