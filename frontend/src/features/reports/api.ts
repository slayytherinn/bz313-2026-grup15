// Gün sonu raporu (H15; docs/CONTRACT.md Bölüm 5.4). Yalnızca yönetici (Bölüm 6).
// Tutarların ve toplamların hepsi sunucudan gelir; ön yüz hesaplamaz (Bölüm 1).
import { apiRequest } from '../../shared/api/client';
import type { StaffRef } from '../../shared/contract';

interface ProductSale {
  productId: number;
  /** Rapordaki ürün adları yalnızca Türkçe gelir. */
  name: string;
  quantity: number;
}

export interface DailyReport {
  /** İş gününün başladığı takvim günü (YYYY-AA-GG). */
  date: string;
  businessDay: { start: string; end: string };
  isClosed: boolean;
  closedAt: string | null;
  closedBy: StaffRef | null;
  cashTotal: number;
  cardTotal: number;
  grandTotal: number;
  orderCounts: { approved: number; rejected: number; cancelled: number };
  topProduct: ProductSale | null;
  products: (ProductSale & { revenue: number })[];
}

export function getDailyReport(day: string, signal: AbortSignal): Promise<DailyReport> {
  return apiRequest<DailyReport>(`/reports/daily?date=${day}`, { signal });
}

/** Günü kapatır; kaydedilen rapor bir daha değişmez (Bölüm 4, madde 44). */
export function closeDay(day: string): Promise<void> {
  return apiRequest<void>(`/reports/daily/${day}/close`, { method: 'POST' });
}
