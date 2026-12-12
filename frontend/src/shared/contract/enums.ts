// docs/CONTRACT.md Bölüm 2'nin ön yüz karşılığı.
// Bu dosya sözleşmedir: değişiklik yalnızca contract/ önekli ayrı bir PR ile yapılır.
// Arka uçtaki backend/src/Kroren.Api/Shared/Contract/Enums.cs ile birebir aynı adları taşır.
// Sunucu bu değerleri JSON'da yazı olarak gönderir ("PendingApproval" gibi).

export const StaffRole = {
  Manager: 'Manager',
  Cashier: 'Cashier',
  Waiter: 'Waiter',
  Printer: 'Printer',
} as const;
export type StaffRole = (typeof StaffRole)[keyof typeof StaffRole];

export const OrderStatus = {
  PendingApproval: 'PendingApproval',
  Approved: 'Approved',
  Rejected: 'Rejected',
  Cancelled: 'Cancelled',
} as const;
export type OrderStatus = (typeof OrderStatus)[keyof typeof OrderStatus];

export const BillStatus = {
  Open: 'Open',
  Closed: 'Closed',
} as const;
export type BillStatus = (typeof BillStatus)[keyof typeof BillStatus];

export const PaymentMethod = {
  Cash: 'Cash',
  Card: 'Card',
} as const;
export type PaymentMethod = (typeof PaymentMethod)[keyof typeof PaymentMethod];

export const PrintJobType = {
  New: 'New',
  Update: 'Update',
  Cancel: 'Cancel',
  /** Masa aktarma fişi (CONTRACT.md Bölüm 8.1). */
  Transfer: 'Transfer',
} as const;
export type PrintJobType = (typeof PrintJobType)[keyof typeof PrintJobType];

export const PrintJobStatus = {
  Pending: 'Pending',
  Printed: 'Printed',
  Failed: 'Failed',
} as const;
export type PrintJobStatus = (typeof PrintJobStatus)[keyof typeof PrintJobStatus];

/** Saklanmaz; açık adisyon ve onay bekleyen siparişlere göre sunucuda hesaplanır. */
export const TableStatus = {
  Empty: 'Empty',
  Occupied: 'Occupied',
  HasPendingOrder: 'HasPendingOrder',
} as const;
export type TableStatus = (typeof TableStatus)[keyof typeof TableStatus];

export const WaiterCallStatus = {
  Open: 'Open',
  Closed: 'Closed',
} as const;
export type WaiterCallStatus = (typeof WaiterCallStatus)[keyof typeof WaiterCallStatus];

export const SessionEndReason = {
  BillClosed: 'BillClosed',
  QrRenewed: 'QrRenewed',
  TableDeactivated: 'TableDeactivated',
  /** Masanın bütün ürünleri başka masaya aktarıldı (CONTRACT.md Bölüm 4, madde 24). */
  ItemsTransferred: 'ItemsTransferred',
} as const;
export type SessionEndReason = (typeof SessionEndReason)[keyof typeof SessionEndReason];

export const AuditAction = {
  OrderApproved: 'OrderApproved',
  OrderRejected: 'OrderRejected',
  OrderItemsChanged: 'OrderItemsChanged',
  OrderCancelled: 'OrderCancelled',
  PaymentRecorded: 'PaymentRecorded',
  PriceChanged: 'PriceChanged',
  SoldOutChanged: 'SoldOutChanged',
  ProductMenuChanged: 'ProductMenuChanged',
  ItemsTransferred: 'ItemsTransferred',
  PaymentCancelled: 'PaymentCancelled',
  PaymentCorrected: 'PaymentCorrected',
} as const;
export type AuditAction = (typeof AuditAction)[keyof typeof AuditAction];
