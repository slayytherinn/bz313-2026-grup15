// Personel oturumu (H14; docs/CONTRACT.md Bölüm 1.4 ve 5.2).
// Token sessionStorage'da tutulur: sekme ya da tarayıcı kapanınca silinir, sayfa
// yenilenince kalır. Kasa bilgisayarı ortak kullanıldığı için bu tercih edildi (#87).

import type { StaffRole } from '../../shared/contract';

export interface StaffUser {
  id: number;
  username: string;
  fullName: string;
  role: StaffRole;
}

/** POST /api/auth/login yanıtı. */
export interface LoginResponse {
  accessToken: string;
  expiresAt: string;
  user: StaffUser;
}

export type StoredSession = LoginResponse;

const STORAGE_KEY = 'kroren.staffSession';

export function loadSession(now: Date = new Date()): StoredSession | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const session = JSON.parse(raw) as StoredSession;
    if (!session.accessToken || new Date(session.expiresAt) <= now) {
      clearSession();
      return null;
    }
    return session;
  } catch {
    return null;
  }
}

export function saveSession(session: StoredSession): void {
  try {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  } catch {
    // Depolama kapalıysa oturum yalnızca bu sayfa açıkken sürer.
  }
}

export function clearSession(): void {
  try {
    sessionStorage.removeItem(STORAGE_KEY);
  } catch {
    // Depolama kapalı; silinecek bir şey yok.
  }
}
