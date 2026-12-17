// Masa yönetimi (docs/CONTRACT.md Bölüm 5.4; Bölüm 4, madde 17–19). Yalnızca yönetici (Bölüm 6).
import { apiRequest } from '../../shared/api/client';
import type { Table } from '../../shared/contract';

/** QR kodunun içindeki adres: <ön yüz adresi>/masa/<qrKey> (Bölüm 1). */
export interface TableQr {
  tableNo: number;
  qrUrl: string;
}

/** Masa ekler; QR anahtarını sunucu üretir. */
export function createTable(no: number): Promise<Table> {
  return apiRequest<Table>('/tables', { method: 'POST', body: { no } });
}

/** Numarayı ya da aktifliği değiştirir; masa silinmez, pasifleştirilir (madde 18). */
export function updateTable(id: number, changes: { no: number } | { isActive: boolean }): Promise<Table> {
  return apiRequest<Table>(`/tables/${id}`, { method: 'PUT', body: changes });
}

export function getTableQr(id: string, signal: AbortSignal): Promise<TableQr> {
  return apiRequest<TableQr>(`/tables/${id}/qr`, { signal });
}

/** Yeni QR üretir; eski QR ve onunla açılmış oturumlar geçersiz olur (madde 17). */
export function renewTableQr(id: string): Promise<TableQr> {
  return apiRequest<TableQr>(`/tables/${id}/qr`, { method: 'POST' });
}
