import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder, staff } from '../../mocks/data';
import { server } from '../../mocks/server';
import { HubEvents, type PrintJobStatusChangedPayload } from '../../shared/contract';
import { fakeHub } from '../../test/fakeHub';
import { saveSession } from '../auth/session';

const FAILED = 'Fiş basılamadı, yazıcıyı kontrol edin.';
const WAITING = 'Fiş yeniden gönderildi, basılmayı bekliyor.';

const masa3Job: PrintJobStatusChangedPayload = {
  printJobId: 9001, orderId: 43, tableNo: 3, status: 'Failed', lastError: 'Kağıt bitti',
};

/** Sunucudaki basılamamış fişler. */
let failedJobs: PrintJobStatusChangedPayload[];

/** Sunucudaki siparişin son fiş durumu. */
let printStatus: PrintJobStatusChangedPayload['status'];

beforeEach(() => {
  failedJobs = [];
  printStatus = 'Pending';
  server.use(
    http.get('/api/orders/43', () => HttpResponse.json({ ...pendingOrder, id: 43, tableNo: 3, status: 'Approved', printStatus })),
    http.get('/api/print-jobs/failed', () => HttpResponse.json(failedJobs)),
    http.post('/api/print-jobs/:id/retry', ({ params }) => {
      leaveFailed(Number(params.id));
      return new HttpResponse(null, { status: 200 });
    }),
  );
});

/** Fiş sunucuda artık "basılamadı" durumunda değildir. */
function leaveFailed(printJobId: number) {
  failedJobs = failedJobs.filter((job) => job.printJobId !== printJobId);
}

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
  const job = { ...masa3Job, status, ...changes };
  leaveFailed(job.printJobId);
  if (status === 'Failed') failedJobs.push(job);
  act(() => fakeHub.current.emit(HubEvents.PrintJobStatusChanged, job));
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
      leaveFailed(9001);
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
    retryReturns(() => {
      leaveFailed(9001);
      return problem(409, 'PRINT_JOB_NOT_FAILED');
    });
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

describe('Kasa · ekran kapalıyken basılamayan fişler (Bölüm 8.2)', () => {
  afterEach(() => sessionStorage.clear());

  it.each(['/kasa', '/kasa/adisyon/310'])('B8.2 · Ekran açılınca basılamamış fiş görünür: %s', async (path) => {
    // Verilen: Masa 3'ün fişi kasa kapalıyken basılamamış
    failedJobs = [masa3Job];

    // Ne zaman: kasiyer ekranı açar
    await openKasa('kasa1', path);

    // O zaman
    expect(await screen.findByRole('alert', { name: 'Masa 3 · #0043' })).toHaveTextContent(FAILED);
  });

  it('B8.2 · Bağlantı kopukken basılamayan fiş, bağlantı dönünce görünür', async () => {
    // Verilen: bağlantı kopukken Masa 3'ün fişi basılamamış
    await openKasa();
    act(() => fakeHub.current.drop());
    failedJobs = [masa3Job];

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    expect(await screen.findByRole('alert', { name: 'Masa 3 · #0043' })).toBeInTheDocument();
  });

  it('B8.2 · Bağlantı kopukken başka kasada çözülen fişin uyarısı kalkar', async () => {
    // Verilen: uyarı ekranda; bağlantı kopukken fiş basılmış
    await openKasa();
    printJobBecomes('Failed');
    act(() => fakeHub.current.drop());
    failedJobs = [];

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert', { name: 'Masa 3 · #0043' })).not.toBeInTheDocument());
  });

  it('B8.2 · Sonucu beklenen fiş, sayfa yenilenince de bekler', async () => {
    // Verilen: fiş yeniden gönderilmiş, sonucu gelmemiş; Masa 7'nin fişi basılamamış
    const page = await openKasa();
    printJobBecomes('Failed');
    printJobBecomes('Pending');
    page.unmount();
    failedJobs = [{ ...masa3Job, printJobId: 9002, orderId: 42, tableNo: 7 }];

    // Ne zaman: kasiyer sayfayı yeniler ve liste yüklenir
    await openKasa();
    await screen.findByRole('alert', { name: 'Masa 7 · #0042' });

    // O zaman
    expect(masa3()).toHaveTextContent(WAITING);
  });

  it('B8.2 · Yeniden gönderilen fiş bağlantı kopukken basılırsa uyarı kalkar', async () => {
    // Verilen: fiş yeniden gönderilmiş; bağlantı kopukken basılmış, olayı bu ekrana ulaşmamış
    await openKasa();
    printJobBecomes('Failed');
    printJobBecomes('Pending');
    act(() => fakeHub.current.drop());
    printStatus = 'Printed';

    // Ne zaman: bağlantı geri gelir
    act(() => fakeHub.current.comeBack());

    // O zaman
    await waitFor(() => expect(screen.queryByRole('alert', { name: 'Masa 3 · #0043' })).not.toBeInTheDocument());
  });

  it('B8.2 · Liste yüklenirken basılamayan fiş kaybolmaz', async () => {
    // Verilen: bağlantı dönünce liste istenmiş; yanıt, Masa 3'ün hatasından önceki hâli taşıyor
    await openKasa();
    let answer!: () => void;
    const delay = new Promise<void>((resolve) => (answer = resolve));
    let asked = false;
    server.use(http.get('/api/print-jobs/failed', async () => {
      asked = true;
      await delay;
      return HttpResponse.json([]);
    }, { once: true }));
    act(() => fakeHub.current.drop());
    act(() => fakeHub.current.comeBack());
    await waitFor(() => expect(asked).toBe(true));
    printJobBecomes('Failed');

    // Ne zaman: eski yanıt gelir, ardından Masa 7'nin fişi listeyle yüklenir
    failedJobs.push({ ...masa3Job, printJobId: 9002, orderId: 42, tableNo: 7 });
    answer();
    await screen.findByRole('alert', { name: 'Masa 7 · #0042' });

    // O zaman
    expect(masa3()).toHaveTextContent(FAILED);
  });

  it('Bölüm 5.3 · Garson için basılamayan fişler istenmez', async () => {
    // Verilen: garsonun bu listeye yetkisi yok
    let asked = false;
    server.use(http.get('/api/print-jobs/failed', () => {
      asked = true;
      return problem(403, 'FORBIDDEN_ROLE');
    }));

    // Ne zaman: garson kasa ekranını açar ve masalar yüklenir
    await openKasa('garson1');
    await screen.findByText('Masa 3');

    // O zaman
    expect(asked).toBe(false);
  });
});
