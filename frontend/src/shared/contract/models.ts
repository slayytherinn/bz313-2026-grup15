// docs/CONTRACT.md Bölüm 5.5'teki yanıt nesnelerinin ön yüz karşılığı.
// Bu dosya sözleşmedir: değişiklik yalnızca contract/ önekli ayrı bir PR ile yapılır.
// Alan adları arka uçtaki Features/Orders/OrderContracts.cs, Features/Payments/BillContracts.cs ve
// Features/Tables/TableMapper.cs kayıtlarıyla birebir aynıdır (JSON'da camelCase); models.test.ts bunu denetler. Diğer nesneler
// (PrintJob, ...) onları kullanan özellik eklenirken buraya eklenir.

import type { LocalizedText } from '../i18n/localized';
import type { BillStatus, OrderStatus, PaymentMethod, PrintJobStatus, TableStatus } from './enums';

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

/** Adisyona yazılmış satır: onaylanmış ve iptal edilmemiş. */
export interface BillItem {
  orderItemId: number;
  orderId: number;
  productName: LocalizedText;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
  /** Ürün seçilerek ödenmiş adet; kasiyere yardımcıdır, kesin bilgi Bill.remaining'dir (Bölüm 4, madde 42). */
  paidQuantity: number;
  /** Satır başka masadan aktarıldıysa kaynak masanın numarası. */
  transferredFromTableNo: number | null;
}

/** Ürün bazlı ödemenin karşıladığı satır ve adet. */
export interface PaymentItem {
  orderItemId: number;
  quantity: number;
}

/** Ödeme silinmez: iptal edilen ödeme de listede kalır. Dört iptal alanı ya hep dolu ya hep boştur. */
export interface Payment {
  id: number;
  method: PaymentMethod;
  amount: number;
  recordedAt: string;
  recordedBy: StaffRef;
  /** Tutar bazlı ödemede boş liste. */
  items: PaymentItem[];
  /** Düzeltmeyle girildiyse yerine geçtiği eski ödeme (Bölüm 4, madde 37). */
  correctedFromPaymentId: number | null;
  cancelledAt: string | null;
  cancelledBy: StaffRef | null;
  /** Onaylayan yönetici; iptali kendisi yaptıysa cancelledBy ile aynı kişi. */
  cancelApprovedBy: StaffRef | null;
  cancelReason: string | null;
}

/** Adisyon. Tutarları sunucu hesaplar; ön yüz hesaplamaz (Bölüm 1). */
export interface Bill {
  id: number;
  tableNo: number;
  status: BillStatus;
  openedAt: string;
  closedAt: string | null;
  items: BillItem[];
  /** Onay bekleyen siparişler; toplama girmez. */
  pendingOrders: Order[];
  payments: Payment[];
  total: number;
  /** İptal edilmemiş ödemelerin toplamı. */
  paid: number;
  remaining: number;
}

/** Masa: GET /api/tables listesinin öğesi ve TableStatusChanged olayının verisi. Durumu ve tutarları sunucu hesaplar. */
export interface Table {
  id: number;
  no: number;
  status: TableStatus;
  /** Açık adisyon yoksa null; o durumda tutarlar 0'dır. */
  openBillId: number | null;
  total: number;
  remaining: number;
  hasOpenWaiterCall: boolean;
  /** Pasif masalar yalnızca yöneticinin listesine gelir (Bölüm 5.4). */
  isActive: boolean;
}
