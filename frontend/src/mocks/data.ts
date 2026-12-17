// Ortak deneme verisi (docs/CONTRACT.md Bölüm 9). Sahte API ve testler bu
// değerleri kullanır; böylece herkesin örneği arka uçla aynı olur.
// Bu dosyadaki değerler sözleşmeden kopyalanır, yeni değer uydurulmaz.

import type { OrderHistory } from '../features/orderHistory/api';
import type { Cancellations, DailyReport } from '../features/reports/api';
import type { Bill, Order, Table } from '../shared/contract';

/** Sözleşme yalnızca Masa 7'nin QR anahtarını verir; diğerleri tanımlı değildir. */
export const TABLE_7_QR_KEY = 'k7Qm2xR9vLp4Tn8wYb3Hs1';

export const tables = Array.from({ length: 10 }, (_, i) => ({ id: i + 1, no: i + 1, isActive: true }));

export const categories = [
  { id: 5, name: { tr: 'Kampanyalı Menüler' }, sortOrder: 0 },
  { id: 1, name: { tr: 'Çorbalar', en: 'Soups', zh: '汤' }, sortOrder: 1 },
  { id: 2, name: { tr: 'Ana Yemekler' }, sortOrder: 2 },
  { id: 3, name: { tr: 'İçecekler' }, sortOrder: 3 },
  { id: 4, name: { tr: 'Tatlılar' }, sortOrder: 4 },
];

export const products = [
  { id: 101, categoryId: 1, name: { tr: 'Mercimek Çorbası', en: 'Lentil Soup', zh: '扁豆汤' }, price: 90.0, isFeatured: true, isSoldOut: false, isBundle: false },
  { id: 201, categoryId: 3, name: { tr: 'Ayran', en: 'Ayran', zh: '酸奶饮料' }, price: 35.0, isFeatured: false, isSoldOut: false, isBundle: false },
  { id: 301, categoryId: 2, name: { tr: 'Mantı' }, price: 180.0, isFeatured: false, isSoldOut: false, isBundle: false },
  { id: 302, categoryId: 2, name: { tr: 'Tavuk Döner' }, price: 160.0, isFeatured: false, isSoldOut: false, isBundle: false },
  { id: 401, categoryId: 4, name: { tr: 'Künefe' }, price: 120.0, isFeatured: false, isSoldOut: true, isBundle: false },
  { id: 501, categoryId: 5, name: { tr: 'Döner + Ayran Menü' }, price: 199.0, isFeatured: false, isSoldOut: false, isBundle: true },
];

/** Deneme personeli. Parola yalnızca sahte API içindir; gerçek parola değildir. */
export const MOCK_PASSWORD = 'deneme123';

export const staff = [
  { id: 1, username: 'yonetici', fullName: 'Yönetici', role: 'Manager' },
  { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  { id: 3, username: 'garson1', fullName: 'Garson', role: 'Waiter' },
  // Fiş programının hesabı (CONTRACT Bölüm 8.3); ekranlara giriş yapamaz.
  { id: 4, username: 'yazici', fullName: 'Fiş programı', role: 'Printer' },
] as const;

/** Sözleşmedeki Order örneği (Bölüm 5.5): Masa 7, 2 Mercimek + 1 Ayran = 215,00 TL, onay bekliyor. */
export const pendingOrder = {
  id: 42, tableNo: 7, billId: 310, status: 'PendingApproval', createdAt: '2026-12-05T16:42:00Z',
  decidedAt: null, decidedBy: null, rejectReason: null, cancelledAt: null, cancelledBy: null,
  customerNote: 'Çorbalar sıcak olsun.', printStatus: null, total: 215.0,
  items: [
    { id: 5001, productId: 101, productName: products[0].name, billId: 310, unitPrice: 90.0, quantity: 2,
      lineTotal: 180.0, isCancelled: false,
      removedIngredients: [{ id: 1001, name: { tr: 'Limon', en: 'Lemon', zh: '柠檬' } }] },
    { id: 5002, productId: 201, productName: products[1].name, billId: 310, unitPrice: 35.0, quantity: 1,
      lineTotal: 35.0, isCancelled: false, removedIngredients: [] },
  ],
} satisfies Order;

/** Sözleşmedeki sipariş geçmişi örneği (Bölüm 5.4): kasa1 Ayranı çıkarmış. */
export const orderHistory = {
  orderId: 42,
  entries: [
    { at: '2026-12-05T16:45:00Z', staff: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya' },
      action: 'OrderItemsChanged', description: '1 × Ayran çıkarıldı', amountChange: -35.0,
      reason: 'Müşteri ayranı istemedi.' },
  ],
} satisfies OrderHistory;

/** Aynı siparişin onaylanmış hâliyle adisyon (Bölüm 5.5 ve 9): 100,00 TL nakit sonrası kalan 115,00 TL. */
export const openBill = {
  id: 310, tableNo: 7, status: 'Open', openedAt: '2026-12-05T16:42:00Z', closedAt: null,
  items: pendingOrder.items.map((item) => ({
    orderItemId: item.id, orderId: pendingOrder.id, productName: item.productName, unitPrice: item.unitPrice,
    quantity: item.quantity, lineTotal: item.lineTotal, paidQuantity: 0, transferredFromTableNo: null,
  })),
  pendingOrders: [],
  payments: [
    { id: 7001, method: 'Cash', amount: 100.0, recordedAt: '2026-12-05T17:10:00Z',
      recordedBy: { id: 2, fullName: 'Ayşe Kaya' }, items: [], correctedFromPaymentId: null,
      cancelledAt: null, cancelledBy: null, cancelApprovedBy: null, cancelReason: null },
  ],
  total: 215.0, paid: 100.0, remaining: 115.0,
} satisfies Bill;

/** Masalar (Bölüm 5.5): Masa 7'nin adisyonu açık, Masa 3 boş. */
export const tableSummaries = [
  { id: 3, no: 3, status: 'Empty', openBillId: null, total: 0, remaining: 0, hasOpenWaiterCall: false, isActive: true },
  { id: 7, no: 7, status: 'HasPendingOrder', openBillId: 310, total: 215.0, remaining: 115.0, hasOpenWaiterCall: false, isActive: true },
] satisfies Table[];

/** Sözleşmedeki gün sonu raporu örneği (Bölüm 5.4, H15 AC1): 600 TL nakit, 350 TL kart. */
export const dailyReport = {
  date: '2026-12-05', businessDay: { start: '2026-12-05T02:00:00Z', end: '2026-12-06T02:00:00Z' },
  isClosed: false, closedAt: null, closedBy: null,
  cashTotal: 600.0, cardTotal: 350.0, grandTotal: 950.0,
  orderCounts: { approved: 14, rejected: 1, cancelled: 0 },
  topProduct: { productId: 101, name: 'Mercimek Çorbası', quantity: 12 },
  products: [
    { productId: 101, name: 'Mercimek Çorbası', quantity: 12, revenue: 1080.0 },
    { productId: 201, name: 'Ayran', quantity: 8, revenue: 280.0 },
  ],
} satisfies DailyReport;

/** Sözleşmedeki iptal listesi örneği (Bölüm 5.4, H16 AC1): 15 Aralık'ta bir sipariş ve bir ödeme. */
export const cancellations = {
  date: '2026-12-15', businessDay: { start: '2026-12-15T02:00:00Z', end: '2026-12-16T02:00:00Z' },
  orders: [
    { orderId: 42, billId: 310, tableNo: 7, amount: 215.0, createdAt: '2026-12-15T10:30:00Z',
      cancelledAt: '2026-12-15T11:05:00Z', cancelledBy: { id: 2, fullName: 'Ayşe Kaya' }, reason: 'Müşteri vazgeçti',
      items: [
        { name: 'Mercimek Çorbası', quantity: 2, unitPrice: 90.0 },
        { name: 'Ayran', quantity: 1, unitPrice: 35.0 },
      ] },
  ],
  payments: [
    { paymentId: 77, billId: 305, tableNo: 3, method: 'Cash', amount: 100.0, recordedAt: '2026-12-15T11:20:00Z',
      recordedBy: { id: 2, fullName: 'Ayşe Kaya' }, cancelledAt: '2026-12-15T11:25:00Z',
      cancelledBy: { id: 2, fullName: 'Ayşe Kaya' }, cancelApprovedBy: { id: 1, fullName: 'Deneme Yönetici' },
      cancelReason: 'Yanlışlıkla nakit girildi', correctedByPaymentIds: [] },
  ],
  totals: {
    orderCount: 1, orderAmount: 215.0, paymentCount: 1, paymentAmount: 100.0, correctionCount: 0, correctionAmount: 0,
  },
} satisfies Cancellations;
