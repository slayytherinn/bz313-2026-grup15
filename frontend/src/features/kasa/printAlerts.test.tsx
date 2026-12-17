import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type PrintJobStatusChangedPayload } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const FAILED = 'Fiş basılamadı, yazıcıyı kontrol edin.';
const WAITING = 'Fiş yeniden gönderildi, basılmayı bekliyor.';

function open(path: string, username: string) {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

/** Kasa ekranını açar; canlı bağlantı kurulana kadar beklenir. */
async function openKasa(username = 'kasa1', path = '/kasa') {
  const view = open(path, username);
  await screen.findByText('Çevrim içi');
  return view;
}

/** Sunucu, Masa 3'ün 43 numaralı siparişinin fişi için sonucu bildirir. */
function printJobBecomes(status: PrintJobStatusChangedPayload['status'], changes: Partial<PrintJobStatusChangedPayload> = {}) {
  act(() => fakeHub.current.emit(HubEvents.PrintJobStatusChanged, {
    printJobId: 9001, orderId: 43, tableNo: 3, status, lastError: 'Kağıt bitti', ...changes,
  }));
}

const alertOf = (name: string) => screen.getByRole('alert', { name });
const masa3 = () => alertOf('Masa 3 · #0043');
const printAgain = () => userEvent.click(within(masa3()).getByRole('button', { name: 'Yeniden bas' }));

function retryReturns(reply: () => Response | Promise<Response>) {
  server.use(http.post('/api/print-jobs/9001/retry', reply));
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });

describe('Kasa · basılamayan fişler (H6 AC2)', () => {
  afterEach(() => sessionStorage.clear());

  it('H6 AC2 · Fiş basılamazsa kasiyer uyarılır', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: Masa 3'ün fişi basılamaz
    printJobBecomes('Failed');

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('H6 AC2 · Yazıcının bildirdiği neden yazar', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: yazıcıda kâğıt biter
    printJobBecomes('Failed', { lastError: 'Kağıt bitti' });

    // O zaman
    expect(masa3()).toHaveTextContent('(Kağıt bitti)');
  });

  it('H6 AC2 · Adisyon ekranındaki kasiyer de uyarılır', async () => {
    // Verilen: kasiyer Masa 7'nin adisyonunda
    await openKasa('kasa1', '/kasa/adisyon/310');

    // Ne zaman: Masa 3'ün fişi basılamaz
    printJobBecomes('Failed');

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('H6 AC2 · Sayfa yenilenince uyarı kaybolmaz', async () => {
    // Verilen: ekranda uyarı var
    const page = await openKasa();
    printJobBecomes('Failed');
    page.unmount();

    // Ne zaman: kasiyer sayfayı yeniler
    await openKasa();

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('H6 · Sorunsuz basılan fiş için uyarı çıkmaz', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: Masa 3'ün fişi basılır
    printJobBecomes('Printed', { lastError: null });

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('B8.2 · Aktarma fişinde masa numarası yerine "Masa aktarma fişi" yazar', async () => {
    // Verilen: kasiyer kasa ekranında
    await openKasa();

    // Ne zaman: siparişi olmayan aktarma fişi basılamaz
    printJobBecomes('Failed', { orderId: null, tableNo: 0 });

    // O zaman
    expect(alertOf('Masa aktarma fişi')).toHaveTextContent(FAILED);
  });

  it('H6 AC2 · Her basılamayan fiş ayrı uyarı olur', async () => {
    // Verilen: Masa 3'ün fişi basılamamış
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: Masa 7'nin fişi de basılamaz
    printJobBecomes('Failed', { printJobId: 9002, orderId: 42, tableNo: 7 });

    // O zaman
    expect(screen.getAllByRole('alert').map((alert) => alert.getAttribute('aria-label')))
      .toEqual(['Masa 3 · #0043', 'Masa 7 · #0042']);
  });

  it('B8.2 · Bir fişin yeniden gönderilmesi diğer uyarıyı değiştirmez', async () => {
    // Verilen: Masa 3'ün ve Masa 7'nin fişleri basılamamış
    await openKasa();
    printJobBecomes('Failed');
    printJobBecomes('Failed', { printJobId: 9002, orderId: 42, tableNo: 7 });

    // Ne zaman: Masa 7'nin fişi yeniden gönderilir
    printJobBecomes('Pending', { printJobId: 9002, orderId: 42, tableNo: 7 });

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('H6 AC2 · Aynı fiş yeniden basılamazsa ikinci uyarı açılmaz', async () => {
    // Verilen: Masa 3'ün fişi basılamamış
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: aynı fiş bir kez daha basılamaz
    printJobBecomes('Failed', { lastError: 'Kapak açık' });

    // O zaman
    expect(screen.getAllByRole('alert')).toHaveLength(1);
  });

  it('Bölüm 5.3 · Garsona uyarı gösterilmez', async () => {
    // Verilen: garson kasa ekranında; fişi yeniden basamaz
    await openKasa('garson1');

    // Ne zaman: Masa 3'ün fişi basılamaz
    printJobBecomes('Failed');

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});

describe('Kasa · fişi yeniden basma (Bölüm 8.2)', () => {
  afterEach(() => sessionStorage.clear());

  it('B8.2 · Yeniden gönderilen fiş "basılmayı bekliyor" olur', async () => {
    // Verilen: Masa 3'ün fişi basılamamış
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: kasiyer yeniden basar
    await printAgain();

    // O zaman
    expect(masa3()).toHaveTextContent(WAITING);
  });

  it('B8.2 · Basılamayan fişin kendi numarası gönderilir', async () => {
    // Verilen: 9001 numaralı fiş basılamamış
    const sent: string[] = [];
    server.use(http.post('/api/print-jobs/:id/retry', ({ params }) => {
      sent.push(String(params.id));
      return new HttpResponse(null, { status: 200 });
    }));
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: kasiyer yeniden basar
    await printAgain();

    // O zaman
    await waitFor(() => expect(sent).toEqual(['9001']));
  });

  it('H6 AC2 · Fiş basılınca uyarı kalkar', async () => {
    // Verilen: fiş yeniden gönderilmiş
    await openKasa();
    printJobBecomes('Failed');
    await printAgain();

    // Ne zaman: yazıcı fişi basar
    printJobBecomes('Printed');

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('B8.2 · Başka kasadan yeniden gönderilen fiş burada da "basılmayı bekliyor" olur', async () => {
    // Verilen: Masa 3'ün fişi basılamamış
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: başka bir kasa fişi yeniden gönderir
    printJobBecomes('Pending');

    // O zaman
    expect(masa3()).toHaveTextContent(WAITING);
  });

  it('B8.2 · Yanıt gecikirken gelen yeni basım hatası kaybolmaz', async () => {
    // Verilen: kasiyer yeniden bastı, yanıt henüz gelmedi
    let answer!: () => void;
    const delay = new Promise<void>((resolve) => (answer = resolve));
    let answered = false;
    retryReturns(async () => {
      await delay;
      answered = true;
      return new HttpResponse(null, { status: 200 });
    });
    await openKasa();
    printJobBecomes('Failed');
    await printAgain();

    // Ne zaman: yazıcı yine basamaz, yanıt ancak sonra gelir
    printJobBecomes('Failed');
    answer();
    await waitFor(() => expect(answered).toBe(true));

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('B8.2 · Fiş artık basılamamış durumda değilse uyarı kalkar (409 PRINT_JOB_NOT_FAILED)', async () => {
    // Verilen: başka kasadan gönderilmiş ama olayı bu ekrana ulaşmamış
    retryReturns(() => problem(409, 'PRINT_JOB_NOT_FAILED'));
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: kasiyer yeniden basar
    await printAgain();

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument());
  });

  it.each([
    ['403 FORBIDDEN_ROLE', () => problem(403, 'FORBIDDEN_ROLE'), 'Fişi yeniden basma yetkiniz yok.'],
    ['404', () => new HttpResponse(null, { status: 404 }), 'Fiş yeniden gönderilemedi; tekrar deneyin.'],
    ['bağlantı yok', () => HttpResponse.error(), 'Sunucuya ulaşılamadı; tekrar deneyin.'],
  ])('B8.2 · Yeniden gönderilemezse nedeni yazar: %s', async (_name, reply, message) => {
    // Verilen: Masa 3'ün fişi basılamamış
    retryReturns(reply);
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: kasiyer yeniden basar
    await printAgain();

    // O zaman
    await waitFor(() => expect(masa3()).toHaveTextContent(message));
  });

  it('B8.2 · Yeniden gönderilemeyen fiş tekrar denenebilir', async () => {
    // Verilen: sunucuya ulaşılamıyor
    retryReturns(() => HttpResponse.error());
    await openKasa();
    printJobBecomes('Failed');

    // Ne zaman: kasiyer yeniden basar
    await printAgain();

    // O zaman
    await waitFor(() => expect(within(masa3()).getByRole('button', { name: 'Yeniden bas' })).toBeEnabled());
  });

  it('B8.2 · Bekleyen fişin uyarısı kapatılabilir', async () => {
    // Verilen: fiş yeniden gönderilmiş, sonucu gelmemiş
    await openKasa();
    printJobBecomes('Failed');
    printJobBecomes('Pending');

    // Ne zaman: kasiyer uyarıyı kapatır
    await userEvent.click(within(masa3()).getByRole('button', { name: 'Tamam' }));

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
