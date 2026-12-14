// docs/CONTRACT.md Bölüm 5.5'teki yanıt nesnelerinin ön yüz karşılığı.
// Bu dosya sözleşmedir: değişiklik yalnızca contract/ önekli ayrı bir PR ile yapılır.
// Alan adları arka uçtaki Features/Orders/OrderContracts.cs kayıtlarıyla birebir aynıdır
// (JSON'da camelCase); models.test.ts bunu denetler. Diğer nesneler (Bill, Table, ...)
// onları kullanan özellik eklenirken buraya eklenir.

import type { LocalizedText } from '../i18n/localized';
import type { OrderStatus, PrintJobStatus } from './enums';

/** Bir işlemi yapan personel (onaylayan, iptal eden). */
export interface StaffRef {
  id: number;
  fullName: string;
}

/** Müşterinin çıkardığı malzeme. */
export interface IngredientRef {
  id: number;
  name: LocalizedText;
}

export interface OrderItem {
  id: number;
  productId: number;
  productName: LocalizedText;
  /** Satırın şu an yazıldığı adisyon; aktarılan satırda hedef masanın adisyonudur. */
  billId: number;
  /** Sipariş anındaki fiyat (Bölüm 4, H8). */
  unitPrice: number;
  quantity: number;
  lineTotal: number;
  /** Satır iptal edilince adet değişmez, bu alan true olur (Bölüm 4, madde 10). */
  isCancelled: boolean;
  removedIngredients: IngredientRef[];
}

/** Order nesnesi. ReceiveNewOrder olayı da bu nesneyi taşır (Bölüm 7). */
export interface Order {
  id: number;
  tableNo: number;
  billId: number;
  status: OrderStatus;
  /** ISO 8601 zaman, saat dilimi bilgisiyle. */
  createdAt: string;
  decidedAt: string | null;
  decidedBy: StaffRef | null;
  rejectReason: string | null;
  /** Yalnızca Cancelled siparişte doludur. */
  cancelledAt: string | null;
  cancelledBy: StaffRef | null;
  customerNote: string | null;
  /** Son fiş işinin durumu; sipariş onaylanmadıysa null. */
  printStatus: PrintJobStatus | null;
  items: OrderItem[];
  /** Siparişin bütün satırlarının toplamı; sunucu hesaplar. */
  total: number;
}
