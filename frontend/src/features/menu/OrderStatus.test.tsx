import { act, fireEvent, render, screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { server } from '../../mocks/server';
import * as client from '../../shared/api/client';
import { HubEvents, OrderStatus } from '../../shared/contract';
import { changeLanguage } from '../../shared/i18n/setup';
import { fakeHub } from '../../test/fakeHub';
import { MenuContent } from './MenuContent';

beforeEach(() => client.setTokenProvider(() => 'mock-table-token-7'));
afterEach(async () => {
  vi.restoreAllMocks();
  client.setTokenProvider(() => null);
  await changeLanguage('tr');
});

async function submit() {
  render(<MemoryRouter><MenuContent /></MemoryRouter>);
  fireEvent.click(await screen.findByLabelText('Ayran – Sepete Ekle'));
  fireEvent.click(screen.getByText('Siparişi Gönder'));
  await screen.findByText('Onay bekleniyor');
  return Number(screen.getByText(/^#\d+$/).textContent.slice(1));
}

function emit(orderId: number, status: OrderStatus, tableNo = 7) {
  act(() => fakeHub.current.emit(HubEvents.OrderStatusChanged, {
    orderId, tableNo, status, printStatus: null,
  }));
}

it('B7.1 · kasiyer onayı bekleme mesajını değiştirir', async () => {
  // Verilen
  const id = await submit();
  // Ne zaman
  emit(id, OrderStatus.Approved);
  // O zaman
  expect(screen.getByRole('status')).toHaveTextContent('Kasiyer onayladı');
  expect(screen.queryByText('Onay bekleniyor')).toBeNull();
});

it('H3 AC2 · son sipariş reddedilince boş adisyon yanıtı bildirimi silmez', async () => {
  // Verilen
  const id = await submit();
  server.use(http.get('/api/public/orders', () => HttpResponse.json([])));
  const api = vi.spyOn(client, 'apiRequest');
  fakeHub.current.drop();
  act(() => fakeHub.current.comeBack());
  // Ne zaman
  emit(id, OrderStatus.Rejected);
  const index = api.mock.calls.findIndex(([path]) => path === '/public/orders');
  expect(index).toBeGreaterThanOrEqual(0);
  await act(async () => { await api.mock.results[index].value; });
  // O zaman
  expect(screen.getByRole('alert')).toHaveTextContent('Siparişiniz onaylanmadı');
  expect(screen.queryByText('Onay bekleniyor')).toBeNull();
});

it('H3 AC2 · POST yanıtından önce gelen ret bekleme mesajıyla ezilmez', async () => {
  // Verilen
  render(<MemoryRouter><MenuContent /></MemoryRouter>);
  fireEvent.click(await screen.findByLabelText('Ayran – Sepete Ekle'));
  server.use(http.post('/api/public/orders', () => {
    fakeHub.current.emit(HubEvents.OrderStatusChanged, {
      orderId: 42, tableNo: 7, status: OrderStatus.Rejected, printStatus: null,
    });
    return HttpResponse.json({ id: 42, tableNo: 7, status: 'PendingApproval', total: 35 });
  }));
  // Ne zaman
  fireEvent.click(screen.getByText('Siparişi Gönder'));
  // O zaman
  expect(await screen.findByRole('alert')).toHaveTextContent('Siparişiniz onaylanmadı');
});

it.each([[1, 7], [0, 8]])('B7.1 · başka sipariş veya masanın reddi yok sayılır (%i, %i)', async (offset, table) => {
  // Verilen
  const id = await submit();
  // Ne zaman
  emit(id + offset, OrderStatus.Rejected, table);
  // O zaman
  expect(screen.getByRole('status')).toHaveTextContent('Onay bekleniyor');
});

it('B7.2 · bağlantı sırasında kaçırılan onay açık adisyondan alınır', async () => {
  // Verilen
  const id = await submit();
  server.use(http.get('/api/public/orders', () => HttpResponse.json([
    { id, tableNo: 7, status: 'Approved', total: 35 },
  ])));
  fakeHub.current.drop();
  // Ne zaman
  act(() => fakeHub.current.comeBack());
  // O zaman
  expect(await screen.findByText('Kasiyer onayladı')).toBeVisible();
});

it.each([
  ['en', 'Your order was not approved'],
  ['zh', '您的订单未获批准'],
] as const)('H3 AC2 · ret bildirimi seçili dilde gösterilir (%s)', async (lang, message) => {
  // Verilen
  const id = await submit();
  await act(() => changeLanguage(lang));
  // Ne zaman
  emit(id, OrderStatus.Rejected);
  // O zaman
  expect(screen.getByRole('alert')).toHaveTextContent(message);
});
