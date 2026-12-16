// Kasa ekranının API çağrıları (docs/CONTRACT.md Bölüm 5.3).
import { apiRequest } from '../../shared/api/client';
import { OrderStatus, type Bill, type Order, type Payment } from '../../shared/contract';

/** Onay bekleyen siparişler; geliş sırasıyla, en eski en üstte (H5 AC2). */
export async function getPendingOrders(signal?: AbortSignal): Promise<Order[]> {
  const orders = await apiRequest<Order[]>(`/orders?status=${OrderStatus.PendingApproval}`, { signal });
  return [...orders].sort(byArrival);
}

/** Siparişi onaylar; sunucu mutfak fişini oluşturur (H3 AC1). */
export function approveOrder(id: number): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/approve`, { method: 'POST' });
}

/** Siparişi nedeniyle reddeder; sipariş mutfağa gitmez (H3 AC2). */
export function rejectOrder(id: number, reason: string): Promise<Order> {
  return apiRequest<Order>(`/orders/${id}/reject`, { method: 'POST', body: { reason } });
}

/** Adisyon: satırlar, ödemeler, toplam, ödenen ve kalan (H4). */
export function getBill(id: string, signal?: AbortSignal): Promise<Bill> {
  return apiRequest<Bill>(`/bills/${id}`, { signal });
}

/** Tutar bazlı ödeme kaydeder; aynı anahtarla tekrar gönderilirse ilk kaydın yanıtı döner (H4). */
export function recordPayment(
  billId: number, body: Pick<Payment, 'method' | 'amount'>, idempotencyKey: string,
): Promise<{ payment: Payment; bill: Bill }> {
  return apiRequest(`/bills/${billId}/payments`, { method: 'POST', body, idempotencyKey });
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
