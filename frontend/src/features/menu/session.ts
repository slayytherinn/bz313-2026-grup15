import { apiRequest } from '../../shared/api/client';

export interface TableSession {
  tableSessionToken: string;
  tableId: number;
  tableNo: number;
  expiresAt: string;
}

export function openTableSession(qrKey: string) {
  return apiRequest<TableSession>('/public/sessions', {
    method: 'POST',
    body: { qrKey },
  });
}