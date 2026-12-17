// Personel hesapları ve yönetici onay PIN'i (docs/CONTRACT.md Bölüm 5.4; Bölüm 4, madde 38). Yalnızca yönetici (Bölüm 6).
import { apiRequest } from '../../shared/api/client';
import type { StaffRole } from '../../shared/contract';
import type { StaffUser } from '../auth/session';

/** Parola hiçbir yanıtta gelmez. */
export interface StaffAccount extends StaffUser {
  isActive: boolean;
}

export interface NewStaff {
  username: string;
  fullName: string;
  role: StaffRole;
  password: string;
}

/** Gönderilmeyen alan değişmez; newPassword parolayı sıfırlar. */
export interface StaffChanges {
  fullName?: string;
  role?: StaffRole;
  isActive?: boolean;
  newPassword?: string;
}

export function getStaff(signal: AbortSignal): Promise<StaffAccount[]> {
  return apiRequest<StaffAccount[]>('/staff', { signal });
}

export function createStaff(account: NewStaff): Promise<StaffAccount> {
  return apiRequest<StaffAccount>('/staff', { method: 'POST', body: account });
}

export function updateStaff(id: number, changes: StaffChanges): Promise<StaffAccount> {
  return apiRequest<StaffAccount>(`/staff/${id}`, { method: 'PATCH', body: changes });
}

/** Giriş yapmış yöneticinin kendi PIN'i. */
export function setApprovalPin(pin: string): Promise<void> {
  return apiRequest<void>('/staff/me/approval-pin', { method: 'PUT', body: { pin } });
}
