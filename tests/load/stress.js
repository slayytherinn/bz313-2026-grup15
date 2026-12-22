// Stres testi: aynı anda sipariş veren masa sayısı basamak basamak artar; sistemin nerede zorlandığı aranır.
// Çalıştırma: k6 run tests/load/stress.js
import { SUMMARY_STATS, cashierScreen, prepare, report, tableRound } from './lib.js';

const STEPS = (__ENV.STEPS || '20,50,100,200').split(',').map(Number);
const ROUNDS = Number(__ENV.ROUNDS || 5);
const STEP_SECONDS = Number(__ENV.STEP_SECONDS || ROUNDS * 3 + 5);
const SECONDS = STEPS.length * STEP_SECONDS + 15;

const scenarios = {
  cashier: { executor: 'per-vu-iterations', exec: 'cashier', vus: 1, iterations: 1, maxDuration: `${SECONDS + 10}s` },
};
// Sınır yok: amaç hedefi tutturmak değil, sınırı bulmak. Boş kurallar, özetin basamak basamak gelmesi içindir.
const thresholds = {};
STEPS.forEach((count, i) => {
  scenarios[`t${count}`] = {
    executor: 'per-vu-iterations',
    exec: 'tables',
    env: { COUNT: String(count) },
    vus: count,
    iterations: ROUNDS,
    startTime: `${2 + i * STEP_SECONDS}s`,
    maxDuration: '2m',
  };
  thresholds[`order_duration{scenario:t${count}}`] = [];
  thresholds[`orders_created{scenario:t${count}}`] = [];
  thresholds[`failures{scenario:t${count}}`] = [];
});

export const options = { summaryTrendStats: SUMMARY_STATS, scenarios, thresholds };

export const setup = () => prepare(Math.max(...STEPS));
export const cashier = (data) => cashierScreen(data, SECONDS);
export const tables = (data) => tableRound(data, Number(__ENV.COUNT));

export function handleSummary(data) {
  const value = (name) => data.metrics[name]?.values.count ?? 0;
  const perStep = STEPS.map((c) =>
    `${c} masa: ${value(`orders_created{scenario:t${c}}`)}/${c * ROUNDS} sipariş, `
      + `${value(`failures{scenario:t${c}}`)} hatalı yanıt`).join('\n');
  const result = report(`Stres testi: ${STEPS.join(' → ')} masa, basamak başına ${ROUNDS} tur`, data, [
    ...STEPS.map((c) => [`Sipariş gönderme, ${c} masa`, `order_duration{scenario:t${c}}`]),
    ['Kasiyere bildirim (bütün basamaklar)', 'notification_delay'],
    ['Sipariş onayı (bütün basamaklar)', 'approve_duration'],
    ['Ödeme (bütün basamaklar)', 'payment_duration'],
  ]);
  return { stdout: `${result.stdout}${perStep}\n` };
}
