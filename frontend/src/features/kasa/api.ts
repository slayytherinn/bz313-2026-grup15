// Kasa ekranının API çağrıları (docs/CONTRACT.md Bölüm 5.3).
import { apiRequest } from '../../shared/api/client';
import {
  OrderStatus, WaiterCallStatus, type Bill, type Order, type Payment, type PaymentItem, type PrintJobStatusChangedPayload,
  type Table, type WaiterCalledPayload,
} from '../../shared/contract';

/** Onay bekleyen siparişler; geliş sırasıyla, en eski en üstte (H5 AC2). */
export async function getPendingOrders(signal?: AbortSignal): Promise<Order[]> {
  const orders = await apiRequest<Order[]>(`/orders?status=${OrderStatus.PendingApproval}`, { signal });
  return [...orders].sort(byArrival);
}

/** Masalar; sunucu masa numarasına göre sıralar. Pasif masaları yalnızca yönetici görür (Bölüm 5.4). */
export function getTables(signal: AbortSignal): Promise<Table[]> {
  return apiRequest<Table[]>('/tables', { signal });
}

/** Süzülmüş siparişler, yeniden eskiye. query: "date=2026-12-05&tableNo=7"; gün, iş günüdür (Bölüm 1). */
export function getOrdersBy(query: string, signal: AbortSignal): Promise<Order[]> {
  return apiRequest<Order[]>(`/orders?${query}`, { signal });
}

export function getOrder(id: number, signal: AbortSignal): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}`, { signal });
}

/** Siparişi onaylar; sunucu mutfak fişini oluşturur (H3 AC1). */
export function approveOrder(id: number): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/approve`, { method: 'POST' });
}

/** Siparişi nedeniyle reddeder; sipariş mutfağa gitmez (H3 AC2). */
export function rejectOrder(id: number, reason: string): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/reject`, { method: 'POST', body: { reason } });
}

/** Bir satırın en fazla adedi (docs/CONTRACT.md Bölüm 1.3). */
export const MAX_ITEM_QUANTITY = 20;

/** Değişen satır ve yeni adedi; 0 satır iptalidir (Bölüm 4, madde 10). */
export interface EditedLine {
  orderItemId: number;
  quantity: number;
}

/** Onay bekleyen ya da onaylanmış siparişin adetlerini düzeltir (H10). */
export function editOrder(id: number, items: EditedLine[], reason: string): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/items`, { method: 'PUT', body: { items, reason } });
}

/** Onaylanmış siparişi iptal eder; sunucu mutfağa iptal fişi gönderir (H10). */
export function cancelOrder(id: number, reason: string): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/cancel`, { method: 'POST', body: { reason } });
}

/** Adisyon: satırlar, ödemeler, toplam, ödenen ve kalan (H4). */
export function getBill(id: string, signal?: AbortSignal): Promise<Bill> {
  return apiRequest<Bill>(`/bills/${id}`, { signal });
}

/** Tutar ya da ürün listesi; ikisi birlikte gönderilemez (Bölüm 4, madde 40). */
export type PaymentRequest = Pick<Payment, 'method'> & ({ amount: number } | { items: PaymentItem[] });

/** Ödeme kaydeder; aynı anahtarla tekrar gönderilirse ilk kaydın yanıtı döner (H4). */
export function recordPayment(
  billId: number, body: PaymentRequest, idempotencyKey: string,
): Promise<{ payment: Payment; bill: Bill }> {
  return apiRequest(`/bills/${billId}/payments`, { method: 'POST', body, idempotencyKey });
}

/** Basılamamış fişler; alanları PrintJobStatusChanged olayıyla aynıdır (Bölüm 8.2). */
export function getFailedPrintJobs(signal: AbortSignal): Promise<PrintJobStatusChangedPayload[]> {
  return apiRequest<PrintJobStatusChangedPayload[]>('/print-jobs/failed', { signal });
}

/** Basılamayan fişi yeniden yazıcıya gönderir (H6, Bölüm 8.2). */
export function retryPrintJob(id: number): Promise<void> {
  return apiRequest<void>(`/print-jobs/${id}/retry`, { method: 'POST' });
}

/** Açık garson çağrıları (H7). Sözleşme yanıtı ayrıca yazmaz; alanlar WaiterCalled olayıyla aynı kabul edilir. */
export function getWaiterCalls(signal: AbortSignal): Promise<WaiterCalledPayload[]> {
  return apiRequest<WaiterCalledPayload[]>(`/waiter-calls?status=${WaiterCallStatus.Open}`, { signal });
}

/** Çağrıyı "ilgilenildi" diye kapatır (H7 AC3). */
export function closeWaiterCall(callId: number): Promise<void> {
  return apiRequest<void>(`/waiter-calls/${callId}/close`, { method: 'POST' });
}

/** Ödeme iptali ve düzeltmesinin ortak alanları; yönetici approvalPin göndermez (Bölüm 4, madde 38). */
export interface PaymentChange {
  reason: string;
  approvalPin?: string;
}

/** Düzeltmede eskisinin yerine geçen ödeme (Bölüm 4, madde 37). */
export type NewPayment = Pick<Payment, 'method' | 'amount'>;

/** Ödemeyi iptal eder; kapalı adisyon yeniden açılır (Bölüm 4, madde 36, 39). */
export function cancelPayment(id: number, body: PaymentChange): Promise<{ payment: Payment; bill: Bill }> {
  return apiRequest(`/payments/${id}/cancel`, { method: 'POST', body });
}

/** Ödemeyi toplamı aynı olan yeni ödemelerle değiştirir (Bölüm 4, madde 37). */
export function correctPayment(
  id: number, body: PaymentChange & { payments: NewPayment[] }, idempotencyKey: string,
): Promise<{ cancelledPayment: Payment; newPayments: Payment[]; bill: Bill }> {
  return apiRequest(`/payments/${id}/correct`, { method: 'POST', body, idempotencyKey });
}

/** Seçilen satırlar ya da hepsi; ikisi birlikte gönderilemez (Bölüm 5.3). */
export type TransferRequest = { targetTableId: number } & ({ allItems: true } | { items: PaymentItem[] });

/** Ürünleri başka masanın adisyonuna taşır; hedefte açık adisyon yoksa açılır (H17, Bölüm 4, madde 20–25). */
export function transferItems(billId: number, body: TransferRequest): Promise<{ sourceBill: Bill; targetBill: Bill }> {
  return apiRequest(`/bills/${billId}/transfer`, { method: 'POST', body });
}

/** Seçilen satırların tutarı; hiçbir şey kaydetmez. */
export function quotePayment(billId: number, items: PaymentItem[], signal: AbortSignal): Promise<{ amount: number }> {
  return apiRequest(`/bills/${billId}/payment-quote`, { method: 'POST', body: { items }, signal });
}

/**
 * Canlı bağlantı kurulamayınca nedeni oturum olabilir: sunucu 401 dönerse istemci oturumu
 * kapatır ve giriş sayfası açılır. Başka hatalar önemsizdir, bağlantı zaten yeniden denenir.
 */
export function checkSession(): void {
  apiRequest('/auth/me').catch(() => {});
}

/** Sunucu yeniden eskiye gönderir; kasada ilk gelen ilk onaylanır. */
export function byArrival(a: Order, b: Order): number {
  return Date.parse(a.createdAt) - Date.parse(b.createdAt) || a.id - b.id;
}
