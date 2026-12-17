// Gün sonu raporu ve iptal listesi (H15, H16; docs/CONTRACT.md Bölüm 5.4). Yalnızca yönetici (Bölüm 6).
// Tutarların ve toplamların hepsi sunucudan gelir; ön yüz hesaplamaz (Bölüm 1).
import { apiRequest } from '../../shared/api/client';
import type { PaymentMethod, StaffRef } from '../../shared/contract';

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

export interface CancelledOrder {
  orderId: number;
  billId: number;
  tableNo: number;
  amount: number;
  createdAt: string;
  cancelledAt: string;
  cancelledBy: StaffRef;
  reason: string;
  items: { name: string; quantity: number; unitPrice: number }[];
}

export interface CancelledPayment {
  paymentId: number;
  billId: number;
  tableNo: number;
  method: PaymentMethod;
  amount: number;
  recordedAt: string;
  recordedBy: StaffRef;
  cancelledAt: string;
  cancelledBy: StaffRef;
  cancelApprovedBy: StaffRef | null;
  cancelReason: string;
  /** Düzeltmeyle bu ödemenin yerine girilenler; düz iptalde boştur. */
  correctedByPaymentIds: number[];
}

export interface Cancellations {
  date: string;
  businessDay: { start: string; end: string };
  orders: CancelledOrder[];
  payments: CancelledPayment[];
  totals: {
    orderCount: number;
    orderAmount: number;
    paymentCount: number;
    paymentAmount: number;
    correctionCount: number;
    correctionAmount: number;
  };
}

export function getDailyReport(day: string, signal: AbortSignal): Promise<DailyReport> {
  return apiRequest<DailyReport>(`/reports/daily?date=${day}`, { signal });
}

export function getCancellations(day: string, signal: AbortSignal): Promise<Cancellations> {
  return apiRequest<Cancellations>(`/reports/cancellations?date=${day}`, { signal });
}

/** Günü kapatır; kaydedilen rapor bir daha değişmez (Bölüm 4, madde 44). */
export function closeDay(day: string): Promise<void> {
  return apiRequest<void>(`/reports/daily/${day}/close`, { method: 'POST' });
}
