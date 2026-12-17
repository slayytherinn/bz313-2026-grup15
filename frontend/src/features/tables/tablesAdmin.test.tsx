import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { staff, TABLE_7_QR_KEY, tableSummaries } from '../../mocks/data';
import { createTableHandlers } from '../../mocks/handlers/tables';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';

const [masa3, masa7] = tableSummaries;
const LIST = '/yonetim/masalar';
const QR = '/yonetim/masalar/7/qr';

function open(path: string, username = 'yonetici') {
  const user = staff.find((member) => member.username === username)!;
  saveSession({
    accessToken: `mock-token-${user.id}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user,
  });
  render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });
const row = (name: string) => screen.findByRole('listitem', { name });
const click = async (name: string) => userEvent.click(await screen.findByRole('button', { name }));
const alert = () => screen.findByRole('alert');

async function add(no: string) {
  if (no) await userEvent.type(await screen.findByLabelText('Masa numarası'), no);
  await click('Masa ekle');
}

/** Masanın satırındaki düğmeye basar. */
async function clickIn(table: string, name: string) {
  await userEvent.click(within(await row(table)).getByRole('button', { name }));
}

describe('Yönetim · masalar (Bölüm 5.4)', () => {
  beforeEach(() => server.use(...createTableHandlers()));
  afterEach(() => sessionStorage.clear());

  it('B5.4 · Yönetim ana sayfasından masalara gidilir', async () => {
    // Verilen: yönetici yönetim ana sayfasında
    open('/yonetim');

    // Ne zaman: "Masalar ve QR"a basar
    await userEvent.click(await screen.findByRole('link', { name: 'Masalar ve QR' }));

    // O zaman
    expect(await row('Masa 7')).toBeInTheDocument();
  });

  it.each([LIST, QR])('Bölüm 6 · Kasiyer %s adresinde "Erişim yok" görür', async (path) => {
    // Verilen: kasiyer giriş yapmış
    // Ne zaman: adresi açar
    open(path, 'kasa1');

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it.each([
    ['boş', masa3, 'Boş'],
    ['adisyonu açık', { ...masa3, openBillId: 311 }, 'Açık adisyon var'],
    ['pasif', { ...masa3, isActive: false }, 'Pasif'],
  ])('B5.5 · Masanın durumu yazar: %s', async (_name, table, label) => {
    // Verilen
    server.use(http.get('/api/tables', () => HttpResponse.json([table])));

    // Ne zaman: yönetici masaları açar
    open(LIST);

    // O zaman
    expect(await row('Masa 3')).toHaveTextContent(label);
  });

  it('B5.4 · Masa eklenince listede görünür', async () => {
    // Verilen: Masa 11 yok
    open(LIST);

    // Ne zaman: yönetici 11 numaralı masayı ekler
    await add('11');

    // O zaman
    expect(await row('Masa 11')).toBeInTheDocument();
  });

  it('B5.4 · Masa eklenince numara alanı boşalır', async () => {
    // Verilen: Masa 11 yok
    open(LIST);

    // Ne zaman: yönetici 11 numaralı masayı ekler
    await add('11');
    await row('Masa 11');

    // O zaman
    expect(screen.getByLabelText('Masa numarası')).toHaveValue('');
  });

  it.each(['', '0', '1000', '7a', '1.5'])('B1.3 · 1–999 dışındaki numara ("%s") gönderilmez', async (no) => {
    // Verilen: sunucu her numarayı kabul ederdi; hata yalnızca ekrandan gelebilir
    server.use(http.post('/api/tables', () => HttpResponse.json(masa3, { status: 201 })));
    open(LIST);

    // Ne zaman: yönetici geçersiz numara yazar
    await add(no);

    // O zaman
    expect(await alert()).toHaveTextContent('Masa numarası 1 ile 999 arasında olmalı.');
  });

  it('B1.3 · Kullanılan numarayla masa eklenemez (409 DUPLICATE_VALUE)', async () => {
    // Verilen: Masa 7 var
    open(LIST);

    // Ne zaman: yönetici yeniden 7 numarayı ekler
    await add('7');

    // O zaman
    expect(await alert()).toHaveTextContent('Bu masa numarası kullanılıyor.');
  });

  it('B5.4 · Masa numarası değiştirilir', async () => {
    // Verilen: Masa 3 var
    open(LIST);

    // Ne zaman: yönetici numarasını 12 yapar
    await clickIn('Masa 3', 'Numarayı değiştir');
    const input = screen.getByLabelText('Yeni masa numarası');
    await userEvent.clear(input);
    await userEvent.type(input, '12');
    await click('Kaydet');

    // O zaman
    expect(await row('Masa 12')).toBeInTheDocument();
  });

  it('B5.4 · Numara alanı masanın şimdiki numarasıyla açılır', async () => {
    // Verilen: Masa 3 var
    open(LIST);

    // Ne zaman: yönetici numarayı değiştirmek ister
    await clickIn('Masa 3', 'Numarayı değiştir');

    // O zaman
    expect(screen.getByLabelText('Yeni masa numarası')).toHaveValue('3');
  });

  it('B4-M18 · Boş masa pasifleştirilir', async () => {
    // Verilen: Masa 3 boş
    open(LIST);

    // Ne zaman: yönetici pasifleştirir
    await clickIn('Masa 3', 'Pasifleştir');

    // O zaman
    expect(await within(await row('Masa 3')).findByText('Pasif')).toBeInTheDocument();
  });

  it('B4-M18 · Pasif masa yeniden açılır', async () => {
    // Verilen: Masa 3 pasifleştirilmiş
    open(LIST);
    await clickIn('Masa 3', 'Pasifleştir');

    // Ne zaman: yönetici yeniden açar
    await click('Yeniden aç');

    // O zaman
    expect(await within(await row('Masa 3')).findByText('Boş')).toBeInTheDocument();
  });

  it('B4-M18 · Açık adisyonu olan masa pasifleştirilemez (409 TABLE_HAS_OPEN_BILL)', async () => {
    // Verilen: Masa 7'nin adisyonu açık
    open(LIST);

    // Ne zaman: yönetici pasifleştirmek ister
    await clickIn('Masa 7', 'Pasifleştir');

    // O zaman
    expect(await alert()).toHaveTextContent('Açık adisyonu olan masa pasifleştirilemez');
  });

  it.each([
    [403, 'FORBIDDEN_ROLE', 'Masaları değiştirme yetkiniz yok.'],
    [404, 'NOT_FOUND', 'Masa bulunamadı.'],
    [400, 'VALIDATION_FAILED', 'Masa numarası 1 ile 999 arasında olmalı.'],
    [500, undefined, 'Değişiklik doğrulanamadı.'],
  ])('B5.4 · Değişiklik kabul edilmezse nedeni yazar (%s %s)', async (status, code, message) => {
    // Verilen: sunucu değişikliği kabul etmiyor
    server.use(http.put('/api/tables/3', () => problem(status, code)));
    open(LIST);

    // Ne zaman: yönetici Masa 3'ü pasifleştirir
    await clickIn('Masa 3', 'Pasifleştir');

    // O zaman
    expect(await alert()).toHaveTextContent(message);
  });

  it('B5.4 · Yanıtı kaybolan değişiklik yapıldıysa liste bunu gösterir', async () => {
    // Verilen: masa eklendi ama yanıtı ulaşmadı
    server.use(http.post('/api/tables', () => {
      server.use(http.get('/api/tables', () => HttpResponse.json([masa3, masa7, { ...masa3, id: 11, no: 11 }])));
      return HttpResponse.error();
    }));
    open(LIST);

    // Ne zaman: yönetici 11 numaralı masayı ekler
    await add('11');

    // O zaman
    expect(await row('Masa 11')).toBeInTheDocument();
  });

  it('B5.4 · Sunucuya ulaşılamazsa listeye bakılması istenir', async () => {
    // Verilen: bağlantı yok
    server.use(http.post('/api/tables', () => HttpResponse.error()));
    open(LIST);

    // Ne zaman: yönetici masa ekler
    await add('11');

    // O zaman
    expect(await alert()).toHaveTextContent('Değişiklik görünmüyorsa tekrar deneyin.');
  });

  it('B5.4 · İstek sürerken ikinci kez gönderilemez', async () => {
    // Verilen: sunucu henüz yanıt vermedi
    let received = false;
    server.use(http.post('/api/tables', () => {
      received = true;
      return new Promise(() => {});
    }));
    open(LIST);

    // Ne zaman: yönetici masa ekler
    await add('11');
    await waitFor(() => expect(received).toBe(true));

    // O zaman
    expect(screen.getByRole('button', { name: 'Masa ekle' })).toBeDisabled();
  });

  it('B5.4 · Yüklenemeyen masalar tekrar denenebilir', async () => {
    // Verilen: masalar yüklenemedi
    server.use(http.get('/api/tables', () => problem(500), { once: true }));
    open(LIST);

    // Ne zaman: yönetici tekrar dener
    await click('Tekrar dene');

    // O zaman
    expect(await row('Masa 3')).toBeInTheDocument();
  });
});

describe('Yönetim · QR kodu (Bölüm 1; madde 17)', () => {
  beforeEach(() => server.use(...createTableHandlers()));
  afterEach(() => {
    sessionStorage.clear();
    vi.restoreAllMocks();
  });

  const image = () => screen.findByRole('img', { name: 'Masa 7 QR kodu' });

  async function renew() {
    await click("QR'ı yenile");
    await click('Evet, yenile');
  }

  it('B5.4 · Masa listesinden QR koduna gidilir', async () => {
    // Verilen: yönetici masalar ekranında
    open(LIST);

    // Ne zaman: Masa 7'nin QR koduna basar
    await userEvent.click(within(await row('Masa 7')).getByRole('link', { name: 'QR kodu' }));

    // O zaman
    expect(await image()).toBeInTheDocument();
  });

  it('B1 · QR adresi sunucudan geldiği gibi yazar', async () => {
    // Verilen: Masa 7'nin adresi /masa/<anahtar>
    // Ne zaman: yönetici QR ekranını açar
    open(QR);

    // O zaman
    expect(await screen.findByText(`https://kroren.example/masa/${TABLE_7_QR_KEY}`)).toBeInTheDocument();
  });

  it('B1 · Adres değişince QR görseli de değişir', async () => {
    // Verilen: Masa 7'nin QR'ı ekranda
    open(QR);
    const before = (await image()).innerHTML;

    // Ne zaman: yönetici QR'ı yeniler
    await renew();
    await screen.findByText(/QR yenilendi/);

    // O zaman
    expect((await image()).innerHTML).not.toBe(before);
  });

  it('B4-M17 · Onaylanmadan QR yenilenmez', async () => {
    // Verilen: Masa 7'nin QR'ı ekranda
    open(QR);

    // Ne zaman: yönetici yenilemeye basar, sonra vazgeçer
    await click("QR'ı yenile");
    await click('Vazgeç');

    // O zaman
    expect(screen.getByText(`https://kroren.example/masa/${TABLE_7_QR_KEY}`)).toBeInTheDocument();
  });

  it('B4-M17 · Yenilemeden önce eski QR\'ın çalışmayacağı yazar', async () => {
    // Verilen: Masa 7'nin QR'ı ekranda
    open(QR);

    // Ne zaman: yönetici yenilemeye basar
    await click("QR'ı yenile");

    // O zaman
    expect(screen.getByText(/Masadaki eski QR artık çalışmaz/)).toBeInTheDocument();
  });

  it('B4-M17 · Yenileme başarısız olursa nedeni yazar', async () => {
    // Verilen: sunucu yenileyemiyor
    server.use(http.post('/api/tables/7/qr', () => problem(500)));
    open(QR);

    // Ne zaman: yönetici QR'ı yeniler
    await renew();

    // O zaman
    expect(await alert()).toHaveTextContent('Değişiklik doğrulanamadı.');
  });

  it('B4-M17 · Yanıtı kaybolan yenileme gerçekleştiyse yeni QR gösterilir', async () => {
    // Verilen: QR yenilendi ama yanıtı ulaşmadı
    server.use(http.post('/api/tables/7/qr', () => {
      const qrUrl = 'https://kroren.example/masa/yeni-anahtar';
      server.use(http.get('/api/tables/7/qr', () => HttpResponse.json({ tableNo: 7, qrUrl })));
      return HttpResponse.error();
    }));
    open(QR);

    // Ne zaman: yönetici QR'ı yeniler
    await renew();

    // O zaman
    expect(await screen.findByText('https://kroren.example/masa/yeni-anahtar')).toBeInTheDocument();
  });

  it('B5.4 · "Yazdır" tarayıcının yazdırma penceresini açar', async () => {
    // Verilen: Masa 7'nin QR'ı ekranda
    const print = vi.spyOn(window, 'print').mockImplementation(() => {});
    open(QR);

    // Ne zaman: yönetici yazdırır
    await click('Yazdır');

    // O zaman
    expect(print).toHaveBeenCalledOnce();
  });

  it('B5.4 · Olmayan masanın QR ekranı "Masa bulunamadı" gösterir', async () => {
    // Verilen: 99 numaralı kayıt yok
    // Ne zaman: yönetici adresini açar
    open('/yonetim/masalar/99/qr');

    // O zaman
    expect(await alert()).toHaveTextContent('Masa bulunamadı.');
  });

  it('B5.4 · Yüklenemeyen QR tekrar denenebilir', async () => {
    // Verilen: QR yüklenemedi
    server.use(http.get('/api/tables/7/qr', () => problem(500), { once: true }));
    open(QR);

    // Ne zaman: yönetici tekrar dener
    await click('Tekrar dene');

    // O zaman
    expect(await image()).toBeInTheDocument();
  });
});
