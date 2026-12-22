// Yük ve stres testlerinin ortak kodu (docs/CONTRACT.md Bölüm 10.1, "Sistem ve yük").
import http from 'k6/http';
import exec from 'k6/execution';
import { sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';
import { WebSocket } from 'k6/websockets';

// Geliştirme arka ucu 5000'de çalışır; test, yanlışlıkla ona gitmesin diye varsayılan olarak 5080'i kullanır.
export const BASE_URL = __ENV.BASE_URL || 'http://localhost:5080';

// Deneme parolası burada tekrarlanmaz, deneme verisinin tanımlandığı dosyadan okunur.
const PASSWORD = open('../../backend/src/Kroren.Api/Data/Seed/DevelopmentSeedData.cs')
  .match(/DemoPassword = "([^"]+)"/)[1];

// Testin kendi masaları: deneme verisindeki 1-10 numaralı masalara dokunulmaz.
const FIRST_TABLE_NO = 101;
const ROUND_MS = 3000;
const RECORD_SEPARATOR = '\x1e'; // SignalR iletileri bu karakterle biter

export const orderDuration = new Trend('order_duration', true);
export const approveDuration = new Trend('approve_duration', true);
export const paymentDuration = new Trend('payment_duration', true);
export const menuDuration = new Trend('menu_duration', true);
export const notificationDelay = new Trend('notification_delay', true);
export const ordersSent = new Counter('orders_sent');
export const ordersCreated = new Counter('orders_created');
export const ordersNotified = new Counter('orders_notified');
export const duplicates = new Counter('duplicates');
export const failures = new Counter('failures');

const json = (token, key) => ({
  headers: {
    'Content-Type': 'application/json',
    ...(token && { Authorization: `Bearer ${token}` }),
    ...(key && { 'Idempotency-Key': key }),
  },
});

function login(username) {
  const res = http.post(`${BASE_URL}/api/auth/login`, JSON.stringify({ username, password: PASSWORD }), json());
  if (res.status !== 200) exec.test.abort(`Giriş yapılamadı (${username}): ${res.status}`);
  return res.json('accessToken');
}

/** Personel girişi yapar, eksik test masalarını ekler ve masaların QR anahtarlarını toplar. */
export function prepare(tableCount) {
  const manager = login('yonetici');
  const existing = new Map(http.get(`${BASE_URL}/api/tables`, json(manager)).json().map((t) => [t.no, t.id]));

  const qrKeys = [];
  for (let no = FIRST_TABLE_NO; no < FIRST_TABLE_NO + tableCount; no++) {
    const id = existing.get(no)
      ?? http.post(`${BASE_URL}/api/tables`, JSON.stringify({ no }), json(manager)).json('id');
    qrKeys.push(http.get(`${BASE_URL}/api/tables/${id}/qr`, json(manager)).json('qrUrl').split('/').pop());
  }
  return { cashier: login('kasa1'), qrKeys, runId: `k6-${Date.now()}` };
}

function check(res, expected, step) {
  if (res.status === expected) return true;
  failures.add(1, { step, status: String(res.status) });
  console.warn(`${step}: beklenen ${expected}, gelen ${res.status} ${String(res.body || res.error).slice(0, 200)}`);
  return false;
}

/** Aynı istek; "twice" ise düğmeye iki kez basılmış gibi aynı anahtarla aynı anda iki kez gider. */
function send(url, body, params, twice, step, idOf) {
  const request = ['POST', url, JSON.stringify(body), params];
  const responses = http.batch(twice ? [request, request] : [request]);
  if (!responses.map((r) => check(r, 201, step)).every(Boolean)) return null;
  if (new Set(responses.map(idOf)).size > 1) duplicates.add(1, { step });
  return responses[0];
}

/** Menüyü açamayan müşteri bir tur bekler. Hemen yeni tura geçse, henüz başlamamış birinin masasını alırdı. */
const waitRound = () => sleep(ROUND_MS / 1000);

let slot; // bu sanal kullanıcının masası
let slotScenario;

/** Bir masanın tam turu: QR, menü, sipariş (bütün masalar aynı anda), kasiyer onayı, parçalı ödeme. */
export function tableRound(data, tableCount) {
  if (slotScenario !== exec.scenario.name) {
    slotScenario = exec.scenario.name;
    slot = exec.scenario.iterationInTest % tableCount;
  }
  const twice = slot % 5 === 0;
  const key = `${data.runId}-${exec.scenario.name}-${slot}-${exec.vu.iterationInScenario}`;

  // Müşteriler QR'ı aynı anda değil, bir saniyeye yayılarak okutur; aynı anda giden siparişlerdir.
  sleep(Math.random());
  const session = http.post(`${BASE_URL}/api/public/sessions`, JSON.stringify({ qrKey: data.qrKeys[slot] }), json());
  if (!check(session, 200, 'session')) return waitRound();
  const customer = session.json('tableSessionToken');

  const menu = http.get(`${BASE_URL}/api/public/menu`, json(customer));
  menuDuration.add(menu.timings.duration);
  if (!check(menu, 200, 'menu')) return waitRound();

  // Bütün masalar aynı saniye sınırını bekler, siparişler aynı anda gider.
  sleep((ROUND_MS - (Date.now() % ROUND_MS)) / 1000);

  // Not, gönderim zamanını taşır: kasiyer bağlantısı bildirimin ne kadar sürdüğünü bundan hesaplar.
  const order = {
    items: [
      { productId: 101, quantity: 2, removedIngredientIds: [] },
      { productId: 201, quantity: 1, removedIngredientIds: [] },
    ],
    customerNote: `${data.runId}|${Date.now()}`,
  };
  ordersSent.add(1);
  const created = send(`${BASE_URL}/api/public/orders`, order, json(customer, key), twice, 'order', (r) => r.json('id'));
  if (!created) return;
  orderDuration.add(created.timings.duration);
  ordersCreated.add(1);

  const approved = http.post(`${BASE_URL}/api/orders/${created.json('id')}/approve`, null, json(data.cashier));
  approveDuration.add(approved.timings.duration);
  if (!check(approved, 200, 'approve')) return;

  // Parçalı ödeme: 100 TL nakit, kalanı kart. Kalan 0 olunca adisyon kapanır.
  const payments = `${BASE_URL}/api/bills/${created.json('billId')}/payments`;
  const idOf = (r) => r.json('payment.id');
  const cash = send(payments, { method: 'Cash', amount: 100 }, json(data.cashier, `${key}-nakit`), false, 'payment', idOf);
  if (!cash) return;
  paymentDuration.add(cash.timings.duration);
  const rest = created.json('total') - 100;
  const card = send(payments, { method: 'Card', amount: rest }, json(data.cashier, `${key}-kart`), twice, 'payment', idOf);
  if (card) paymentDuration.add(card.timings.duration);
}

/** Kasiyer ekranı: SignalR'a bağlanır ve ReceiveNewOrder olaylarının gecikmesini ölçer. */
export function cashierScreen(data, seconds) {
  const url = `${BASE_URL.replace('http', 'ws')}/hubs/restaurant?access_token=${data.cashier}`;
  const socket = new WebSocket(url);
  socket.addEventListener('open', () => {
    socket.send(JSON.stringify({ protocol: 'json', version: 1 }) + RECORD_SEPARATOR);
    const ping = setInterval(() => socket.send(JSON.stringify({ type: 6 }) + RECORD_SEPARATOR), 10000);
    setTimeout(() => {
      clearInterval(ping);
      socket.close();
    }, seconds * 1000);
  });
  socket.addEventListener('message', (event) => {
    const now = Date.now();
    for (const part of event.data.split(RECORD_SEPARATOR).filter(Boolean)) {
      const message = JSON.parse(part);
      if (message.target !== 'ReceiveNewOrder') continue;
      const [runId, sentAt] = (message.arguments[0].customerNote || '').split('|');
      if (runId !== data.runId) continue;
      ordersNotified.add(1);
      notificationDelay.add(now - Number(sentAt));
    }
  });
  socket.addEventListener('error', (e) => {
    failures.add(1, { step: 'signalr', status: '0' });
    console.warn(`signalr: ${e.error}`);
  });
}

export const SUMMARY_STATS = ['avg', 'med', 'p(95)', 'p(99)', 'max'];

const COLUMNS = ['avg', 'p(95)', 'p(99)', 'max'];
const count = (metrics, name) => metrics[name]?.values.count ?? 0;

/** Sonucu rapora konabilecek bir Markdown tablosu olarak yazar. rows: [başlık, metrik adı] */
export function report(title, data, rows) {
  const { metrics } = data;
  const lines = [
    `### ${title}`,
    '',
    '| Ölçüm (ms) | Ortalama | p95 | p99 | En kötü |',
    '|---|---|---|---|---|',
    ...rows
      .filter(([, name]) => metrics[name]?.values.max !== undefined)
      .map(([label, name]) => `| ${label} | ${COLUMNS.map((c) => Math.round(metrics[name].values[c])).join(' | ')} |`),
    '',
    `Gönderilen sipariş: ${count(metrics, 'orders_sent')} · kaydedilen: ${count(metrics, 'orders_created')}`
      + ` · kasaya bildirilen: ${count(metrics, 'orders_notified')}`
      + ` · mükerrer: ${count(metrics, 'duplicates')} · hatalı yanıt: ${count(metrics, 'failures')}`,
    '',
  ];
  const rules = Object.values(metrics).flatMap((m) => Object.keys(m.thresholds || {}));
  const failed = Object.entries(metrics).flatMap(([name, m]) =>
    Object.entries(m.thresholds || {}).filter(([, t]) => !t.ok).map(([rule]) => `${name}: ${rule}`));
  if (rules.length) lines.push(failed.length ? `Tutmayan hedefler: ${failed.join('; ')}` : 'Bütün hedefler tuttu.', '');
  return { stdout: `\n${lines.join('\n')}\n` };
}
