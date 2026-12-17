// Siparişin değişiklik geçmişi (H10, docs/CONTRACT.md Bölüm 5.4). Yalnızca yönetici (Bölüm 6).
import { apiRequest } from '../../shared/api/client';
import type { AuditAction } from '../../shared/contract';

export interface OrderHistoryEntry {
  at: string;
  staff: { id: number; username: string; fullName: string };
  action: AuditAction;
  /** Sunucunun yazdığı Türkçe cümle (ör. "1 × Ayran çıkarıldı"). */
  description: string;
  /** Değişikliğin adisyon toplamına etkisi; tutar değişmediyse 0. */
  amountChange: number;
  reason: string | null;
}

export interface OrderHistory {
  orderId: number;
  entries: OrderHistoryEntry[];
}

export function getOrderHistory(orderId: string, signal?: AbortSignal): Promise<OrderHistory> {
  return apiRequest<OrderHistory>(`/orders/${orderId}/history`, { signal });
}
