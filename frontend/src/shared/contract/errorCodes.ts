// docs/CONTRACT.md Bölüm 1.2'nin ön yüz karşılığı. Sözleşme dosyasıdır.
// Arka uçtaki Shared/Contract/ErrorCodes.cs ile birebir aynıdır.
// Hata yanıtının `code` alanında gelir; ekranlar hangi mesajı göstereceğine buna bakarak karar verir.

export const ErrorCodes = {
  ValidationFailed: 'VALIDATION_FAILED',
  EmptyCart: 'EMPTY_CART',
  InvalidCredentials: 'INVALID_CREDENTIALS',
  TableSessionRequired: 'TABLE_SESSION_REQUIRED',
  ForbiddenRole: 'FORBIDDEN_ROLE',
  TableNotFound: 'TABLE_NOT_FOUND',
  NotFound: 'NOT_FOUND',
  ProductUnavailable: 'PRODUCT_UNAVAILABLE',
  IngredientNotRemovable: 'INGREDIENT_NOT_REMOVABLE',
  OrderNotPending: 'ORDER_NOT_PENDING',
  OrderNotEditable: 'ORDER_NOT_EDITABLE',
  AmountExceedsRemaining: 'AMOUNT_EXCEEDS_REMAINING',
  BillClosed: 'BILL_CLOSED',
  DuplicateValue: 'DUPLICATE_VALUE',
  TableHasOpenBill: 'TABLE_HAS_OPEN_BILL',
  BillHasPayments: 'BILL_HAS_PAYMENTS',
  OrderItemNotTransferable: 'ORDER_ITEM_NOT_TRANSFERABLE',
  TableInactive: 'TABLE_INACTIVE',
  PrintJobNotFailed: 'PRINT_JOB_NOT_FAILED',
  PrintJobNotPending: 'PRINT_JOB_NOT_PENDING',
  BillHasPendingOrders: 'BILL_HAS_PENDING_ORDERS',
  TotalBelowPaid: 'TOTAL_BELOW_PAID',
  InvalidApprovalPin: 'INVALID_APPROVAL_PIN',
  PaymentAlreadyCancelled: 'PAYMENT_ALREADY_CANCELLED',
  PaymentOutsideBusinessDay: 'PAYMENT_OUTSIDE_BUSINESS_DAY',
  OrderItemNotPayable: 'ORDER_ITEM_NOT_PAYABLE',
  DayAlreadyClosed: 'DAY_ALREADY_CLOSED',
  DayHasOpenBills: 'DAY_HAS_OPEN_BILLS',
  BusinessDayClosed: 'BUSINESS_DAY_CLOSED',
} as const;
export type ErrorCode = (typeof ErrorCodes)[keyof typeof ErrorCodes];
