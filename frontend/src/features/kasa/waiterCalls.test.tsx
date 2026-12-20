import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type WaiterCalledPayload } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const masa5: WaiterCalledPayload = { callId: 11, tableNo: 5, createdAt: '2026-12-05T16:42:00Z' };
const masa7: WaiterCalledPayload = { callId: 12, tableNo: 7, createdAt: '2026-12-05T16:40:00Z' };

/** Sunucudaki açık çağrılar. */
let openCalls: WaiterCalledPayload[];

beforeEach(() => {
  openCalls = [];
  server.use(
    http.get('/api/waiter-calls', ({ request }) =>
      HttpResponse.json(new URL(request.url).searchParams.get('status') === 'Open' ? openCalls : [])),
    http.post('/api/waiter-calls/:id/close', ({ params }) => {
      openCalls = openCalls.filter((call) => call.callId !== Number(params.id));
      return new HttpResponse(null, { status: 200 });
    }),
  );
});
afterEach(() => sessionStorage.clear());

/** Kasa ekranını açar; canlı bağlantı kurulana kadar beklenir. */
async function openKasa(username = 'kasa1') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={['/kasa']}>
      <AppRoutes />
    </MemoryRouter>,
  );
  await screen.findByText('Çevrim içi');
}

/** Müşteri garson çağırır. */
function customerCalls(call: WaiterCalledPayload) {
  openCalls = [...openCalls.filter((old) => old.callId !== call.callId), call];
  act(() => fakeHub.current.emit(HubEvents.WaiterCalled, call));
}

const CALL = { name: 'Masa 5 garson çağırıyor' };
const alert = () => screen.findByRole('alert', CALL);
const attend = async () => userEvent.click(within(await alert()).getByRole('button', { name: 'İlgilenildi' }));

function closeReturns(reply: () => Response | Promise<Response>) {
  server.use(http.post('/api/waiter-calls/11/close', reply));
}

describe('Kasa · garson çağrıları (H7)', () => {
  it('H7 AC1 · Müşteri garson çağırınca "Masa 5 garson çağırıyor" uyarısı çıkar', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: Masa 5 garson çağırır
    customerCalls(masa5);

    // O zaman
    expect(await alert()).toHaveTextContent('Masa 5 garson çağırıyor');
  });

  it('H7 · Çağrının saati yazar', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: Masa 5, 19.42'de garson çağırır
    customerCalls(masa5);

    // O zaman
    expect(await alert()).toHaveTextContent('19.42');
  });

  it('H7 · Ekran açılmadan önceki açık çağrı görünür', async () => {
    // Verilen: Masa 5 çağırdığında kasa ekranı kapalıydı
    openCalls = [masa5];

    // Ne zaman: kasiyer ekranı açar
    await openKasa();

    // O zaman
    expect(await alert()).toBeInTheDocument();
  });

  it('B7.2 · Bağlantı kopukken gelen çağrı, bağlantı dönünce görünür', async () => {
    // Verilen: bağlantı kopukken Masa 5 çağırdı
    await openKasa();
    act(() => fakeHub.current.drop());
    openCalls = [masa5];

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    expect(await alert()).toBeInTheDocument();
  });

  it('H7 AC2 · Aynı çağrı yeniden bildirilirse ikinci uyarı oluşmaz', async () => {
    // Verilen: Masa 5'in çağrısı açık
    await openKasa();
    customerCalls(masa5);

    // Ne zaman: aynı çağrı bir kez daha bildirilir
    customerCalls(masa5);

    // O zaman
    expect(screen.getAllByRole('alert', CALL)).toHaveLength(1);
  });

  it('H7 · En uzun bekleyen masa en üsttedir', async () => {
    // Verilen: Masa 5 çağırmış
    await openKasa();
    customerCalls(masa5);

    // Ne zaman: daha önce çağırmış olan Masa 7'nin çağrısı da ulaşır
    customerCalls(masa7);

    // O zaman
    expect(screen.getAllByRole('alert').map((call) => call.getAttribute('aria-label')))
      .toEqual(['Masa 7 garson çağırıyor', 'Masa 5 garson çağırıyor']);
  });

  it('H7 · Önceden istenmiş listenin geç gelen yanıtı, canlı gelen çağrıyı silmez', async () => {
    // Verilen: çağrıdan önceki boş listenin yanıtı bekleniyor; sonraki istekler başarısız olacak
    await openKasa();
    let answer!: () => void;
    const delay = new Promise<void>((resolve) => (answer = resolve));
    let called = false;
    let asked = false;
    let askedAgain = false;
    server.use(http.get('/api/waiter-calls', async () => {
      if (called) {
        askedAgain = true;
        return new HttpResponse(null, { status: 500 });
      }
      asked = true;
      await delay;
      return HttpResponse.json([]);
    }));
    act(() => fakeHub.current.drop());
    act(() => fakeHub.current.comeBack());
    await waitFor(() => expect(asked).toBe(true));

    // Ne zaman: Masa 5 çağırır, eski yanıt ancak sonra gelir
    called = true;
    customerCalls(masa5);
    answer();
    await waitFor(() => expect(askedAgain).toBe(true));

    // O zaman
    expect(await alert()).toBeInTheDocument();
  });

  it('H7 · Çağrılar yüklenemese de canlı gelen çağrı görünür', async () => {
    // Verilen: çağrı listesi alınamıyor
    server.use(http.get('/api/waiter-calls', () => new HttpResponse(null, { status: 500 })));
    await openKasa();

    // Ne zaman: Masa 5 garson çağırır
    customerCalls(masa5);

    // O zaman
    expect(await alert()).toBeInTheDocument();
  });
});

describe('Kasa · garson çağrısını kapatma (H7 AC3)', () => {
  it.each(['kasa1', 'yonetici', 'garson1'])('H7 AC3 · Giriş yapmış personel çağrıyı kapatır: %s', async (username) => {
    // Verilen: Masa 5'in çağrısı açık
    openCalls = [masa5];
    await openKasa(username);

    // Ne zaman: personel "İlgilenildi"ye basar
    await attend();

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert', CALL)).not.toBeInTheDocument());
  });

  it('B5.3 · Uyarıdaki çağrının numarası gönderilir', async () => {
    // Verilen: Masa 5'in 11 numaralı çağrısı açık
    const closed: unknown[] = [];
    server.use(http.post('/api/waiter-calls/:id/close', ({ params }) => {
      closed.push(params.id);
      return new HttpResponse(null, { status: 200 });
    }));
    openCalls = [masa5];
    await openKasa();

    // Ne zaman: kasiyer kapatır
    await attend();

    // O zaman
    await waitFor(() => expect(closed).toEqual(['11']));
  });

  it('H7 · Bir çağrının kapanması diğerini kaldırmaz', async () => {
    // Verilen: Masa 5 ve Masa 7 çağırmış
    openCalls = [masa5, masa7];
    await openKasa();

    // Ne zaman: Masa 5 ile ilgilenilir
    await attend();
    await waitFor(() => expect(screen.queryByRole('alert', CALL)).not.toBeInTheDocument());

    // O zaman
    expect(screen.getByRole('alert', { name: 'Masa 7 garson çağırıyor' })).toBeInTheDocument();
  });

  it('H7 · Çağrı kapanınca masalar yenilenir', async () => {
    // Verilen: Masa 5'in çağrısı açık; masa listesi yalnızca kapatınca değişecek
    openCalls = [masa5];
    closeReturns(() => {
      openCalls = [];
      server.use(http.get('/api/tables', () => HttpResponse.json([
        { id: 5, no: 55, status: 'Empty', openBillId: null, total: 0, remaining: 0, hasOpenWaiterCall: false, isActive: true },
      ])));
      return new HttpResponse(null, { status: 200 });
    });
    await openKasa();

    // Ne zaman: kasiyer kapatır
    await attend();

    // O zaman
    expect(await screen.findByText('Masa 55')).toBeInTheDocument();
  });

  it('H7 · Başka kasada kapatılan çağrı, masa yenilenince kalkar', async () => {
    // Verilen: Masa 5'in çağrısı ekranda, başka kasa kapatmış
    openCalls = [masa5];
    await openKasa();
    await alert();
    openCalls = [];

    // Ne zaman: masanın durumu değişti olayı gelir
    act(() => fakeHub.current.emit(HubEvents.TableStatusChanged, {
      id: 5, no: 5, status: 'Empty', openBillId: null, total: 0, remaining: 0, hasOpenWaiterCall: false, isActive: true,
    }));

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert', CALL)).not.toBeInTheDocument());
  });

  it('B5.3 · Çağrı artık yoksa uyarı kalkar (404)', async () => {
    // Verilen: sunucuda çağrı bulunamıyor
    openCalls = [masa5];
    closeReturns(() => HttpResponse.json({ status: 404, code: 'NOT_FOUND' }, { status: 404 }));
    await openKasa();

    // Ne zaman: kasiyer kapatır
    await attend();

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert', CALL)).not.toBeInTheDocument());
  });

  it.each([
    ['500', () => new HttpResponse(null, { status: 500 }), 'Çağrı kapatılamadı; tekrar deneyin.'],
    ['bağlantı yok', () => HttpResponse.error(), 'Sunucuya ulaşılamadı; tekrar deneyin.'],
  ])('H7 · Kapatılamazsa nedeni yazar: %s', async (_name, reply, message) => {
    // Verilen: Masa 5'in çağrısı açık, sunucu kapatamıyor
    openCalls = [masa5];
    closeReturns(reply);
    await openKasa();

    // Ne zaman: kasiyer kapatır
    await attend();

    // O zaman
    await waitFor(async () => expect(await alert()).toHaveTextContent(message));
  });

  it('H7 · Kapatılamayan çağrı tekrar denenebilir', async () => {
    // Verilen: ilk deneme başarısız oldu
    openCalls = [masa5];
    closeReturns(() => HttpResponse.error());
    await openKasa();
    await attend();

    // Ne zaman: hata görünür
    await screen.findByText(/Sunucuya ulaşılamadı; tekrar deneyin/);

    // O zaman
    expect(within(await alert()).getByRole('button', { name: 'İlgilenildi' })).toBeEnabled();
  });

  it('H7 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    openCalls = [masa5];
    closeReturns(() => new Promise<Response>(() => {}));
    await openKasa();

    // Ne zaman: kasiyer kapatır
    await attend();

    // O zaman
    expect(within(await alert()).getByRole('button', { name: 'İlgilenildi' })).toBeDisabled();
  });
});
