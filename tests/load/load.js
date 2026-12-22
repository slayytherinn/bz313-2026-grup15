// Yük testi: 20 masa aynı anda sipariş verir (gereksinim raporu Bölüm 4, kapasite ve anlık bildirim).
// Çalıştırma: k6 run tests/load/load.js
import { SUMMARY_STATS, cashierScreen, prepare, report, tableRound } from './lib.js';

const TABLES = Number(__ENV.TABLES || 20);
const ROUNDS = Number(__ENV.ROUNDS || 15);
const SECONDS = ROUNDS * 3 + 10;

export const options = {
  summaryTrendStats: SUMMARY_STATS,
  scenarios: {
    cashier: { executor: 'per-vu-iterations', exec: 'cashier', vus: 1, iterations: 1, maxDuration: `${SECONDS + 10}s` },
    tables: { executor: 'per-vu-iterations', exec: 'tables', vus: TABLES, iterations: ROUNDS, startTime: '2s', maxDuration: '3m' },
  },
  thresholds: {
    order_duration: ['max<=2000'],
    notification_delay: ['max<=2000'],
    failures: ['count==0'],
    duplicates: ['count==0'],
    orders_created: [`count==${TABLES * ROUNDS}`],
    orders_notified: [`count==${TABLES * ROUNDS}`],
  },
};

export const setup = () => prepare(TABLES);
export const cashier = (data) => cashierScreen(data, SECONDS);
export const tables = (data) => tableRound(data, TABLES);

export const handleSummary = (data) => report(`Yük testi: ${TABLES} masa, ${ROUNDS} tur`, data, [
  ['Sipariş gönderme', 'order_duration'],
  ['Kasiyere bildirim', 'notification_delay'],
  ['Menü', 'menu_duration'],
  ['Sipariş onayı', 'approve_duration'],
  ['Ödeme', 'payment_duration'],
]);
