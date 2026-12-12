// docs/CONTRACT.md Bölüm 7'nin ön yüz karşılığı. Sözleşme dosyasıdır.
// Olay adları arka uçtaki Shared/Contract/HubEvents.cs ile, olay verileri
// RealtimePayloads.cs ile birebir aynıdır. JSON'da alan adları camelCase gelir.
// İstemci hub'a olay göndermez, yalnızca dinler. Grupları (staff, tables, ...)
// sunucu belirlediği için ön yüzde karşılıkları yoktur.

import type {
  BillStatus,
  OrderStatus,
  PaymentMethod,
  PrintJobStatus,
  SessionEndReason,
} from './enums';

export const HubEvents = {
  ReceiveNewOrder: 'ReceiveNewOrder',
  OrderStatusChanged: 'OrderStatusChanged',
  PaymentRecorded: 'PaymentRecorded',
  TableStatusChanged: 'TableStatusChanged',
  ProductAvailabilityChanged: 'ProductAvailabilityChanged',
  WaiterCalled: 'WaiterCalled',
  PrintJobCreated: 'PrintJobCreated',
  PrintJobStatusChanged: 'PrintJobStatusChanged',
  SessionEnded: 'SessionEnded',
  PaymentCancelled: 'PaymentCancelled',
} as const;
export type HubEvent = (typeof HubEvents)[keyof typeof HubEvents];

// Olay verileri. Tam nesne taşıyan olayların (ReceiveNewOrder: Order,
// TableStatusChanged: Table, PrintJobCreated: PrintJob) tipleri Bölüm 5.5 ve 8'dedir;
// onlar o nesneleri kullanan özellik eklenirken tanımlanır.

export interface OrderStatusChangedPayload {
  orderId: number;
  tableNo: number;
  status: OrderStatus;
  printStatus: PrintJobStatus | null;
}

export interface PaymentRecordedPayload {
  billId: number;
  tableNo: number;
  paymentId: number;
  method: PaymentMethod;
  amount: number;
  remaining: number;
  billStatus: BillStatus;
}

export interface ProductAvailabilityChangedPayload {
  productId: number;
  isAvailable: boolean;
}

export interface WaiterCalledPayload {
  callId: number;
  tableNo: number;
  /** ISO 8601 zaman, saat dilimi bilgisiyle. */
  createdAt: string;
}

export interface PrintJobStatusChangedPayload {
  printJobId: number;
  /** Masa aktarma fişinin siparişi yoktur; o durumda null gelir. */
  orderId: number | null;
  tableNo: number;
  status: PrintJobStatus;
  lastError: string | null;
}

export interface SessionEndedPayload {
  tableNo: number;
  reason: SessionEndReason;
}

/** Ödeme iptal edilince; ödeme düzeltmesinde de eski ödeme için önce bu olay gelir. */
export interface PaymentCancelledPayload {
  billId: number;
  tableNo: number;
  paymentId: number;
  remaining: number;
  billStatus: BillStatus;
}
