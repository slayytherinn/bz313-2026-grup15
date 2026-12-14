// Kasa ekranının API çağrıları (docs/CONTRACT.md Bölüm 5.3).
import { apiRequest } from '../../shared/api/client';
import { OrderStatus, type Order } from '../../shared/contract';

/** Onay bekleyen siparişler; geliş sırasıyla, en eski en üstte (H5 AC2). */
export async function getPendingOrders(signal?: AbortSignal): Promise<Order[]> {
  const orders = await apiRequest<Order[]>(`/orders?status=${OrderStatus.PendingApproval}`, { signal });
  return [...orders].sort(byArrival);
}

/** Sunucu yeniden eskiye gönderir; kasada ilk gelen ilk onaylanır. */
export function byArrival(a: Order, b: Order): number {
  return Date.parse(a.createdAt) - Date.parse(b.createdAt) || a.id - b.id;
}
