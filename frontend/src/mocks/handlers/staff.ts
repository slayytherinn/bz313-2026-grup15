// Sahte API: personel hesapları ve yönetici onay PIN'i (docs/CONTRACT.md Bölüm 5.4).
import { http, HttpResponse } from 'msw';
import type { NewStaff, StaffAccount, StaffChanges } from '../../features/staff/api';
import { staff } from '../data';

const problem = (status: number, code: string) => HttpResponse.json({ status, code }, { status });

/** Hesapları aklında tutar; hesap değiştiren her test kendi kopyasını oluşturur. */
export function createStaffHandlers() {
  let accounts: StaffAccount[] = staff.map((account) => ({ ...account, isActive: true }));

  return [
    http.get('/api/staff', () => HttpResponse.json(accounts)),

    http.post('/api/staff', async ({ request }) => {
      const { username, fullName, role, password } = (await request.json()) as NewStaff;
      if (!username || !fullName || password.length < 8) return problem(400, 'VALIDATION_FAILED');
      if (accounts.some((account) => account.username === username)) return problem(409, 'DUPLICATE_VALUE');
      const added = { id: 100 + accounts.length, username, fullName, role, isActive: true };
      accounts = [...accounts, added];
      return HttpResponse.json(added, { status: 201 });
    }),

    http.patch('/api/staff/:id', async ({ params, request }) => {
      const old = accounts.find((account) => account.id === Number(params.id));
      if (!old) return problem(404, 'NOT_FOUND');
      const { newPassword, ...changes } = (await request.json()) as StaffChanges;
      if (newPassword !== undefined && newPassword.length < 8) return problem(400, 'VALIDATION_FAILED');
      const updated = { ...old, ...changes };
      accounts = accounts.map((account) => (account === old ? updated : account));
      return HttpResponse.json(updated);
    }),

    http.put('/api/staff/me/approval-pin', async ({ request }) => {
      const { pin } = (await request.json()) as { pin: string };
      return /^\d{4}$/.test(pin) ? new HttpResponse(null, { status: 204 }) : problem(400, 'VALIDATION_FAILED');
    }),
  ];
}

export const staffHandlers = createStaffHandlers();
