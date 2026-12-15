import { apiRequest } from '../../shared/api/client';

export interface TableSession {
  tableSessionToken: string;
  tableId: number;
  tableNo: number;
  expiresAt: string;
}

const STORAGE_KEY = 'kroren.tableSession';

export function loadTableSession(qrKey: string): TableSession | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    if (!raw) return null;

    const stored = JSON.parse(raw) as {
      qrKey: string;
      session: TableSession;
    };

    const session = stored.session;

    if (
      stored.qrKey !== qrKey ||
      !session?.tableSessionToken ||
      !Number.isInteger(session.tableId) ||
      !Number.isInteger(session.tableNo) ||
      !Number.isFinite(Date.parse(session.expiresAt)) ||
      Date.parse(session.expiresAt) <= Date.now()
    ) {
      clearTableSession();
      return null;
    }

    return session;
  } catch {
    clearTableSession();
    return null;
  }
}

export function saveTableSession(qrKey: string, session: TableSession) {
  try {
    sessionStorage.setItem(
      STORAGE_KEY,
      JSON.stringify({ qrKey, session })
    );
  } catch {
    // Depolama kapalıysa oturum bellekte tutulur.
  }
}

export function clearTableSession() {
  try {
    sessionStorage.removeItem(STORAGE_KEY);
  } catch {
    // Depolama kapalı.
  }
}

export function openTableSession(qrKey: string) {
  return apiRequest<TableSession>('/public/sessions', {
    method: 'POST',
    body: { qrKey },
  });
}
