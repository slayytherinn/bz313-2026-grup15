import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { staff } from '../../mocks/data';
import { createStaffHandlers } from '../../mocks/handlers/staff';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';

const STAFF = '/yonetim/personel';
const cashier = { ...staff[1], isActive: true };

function open(path = STAFF, username = 'yonetici') {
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
const row = async (username: string) => within(await screen.findByRole('listitem', { name: username }));
const addSection = async () => within(await screen.findByRole('region', { name: 'Personel ekle' }));
const pinSection = async () => within(await screen.findByRole('region', { name: "Onay PIN'im" }));
const alert = () => screen.findByRole('alert');

async function add(values: { username?: string; fullName?: string; password?: string } = {}) {
  const { username = 'kasa2', fullName = 'Deniz Ak', password = 'parola-123' } = values;
  const form = await addSection();
  if (username) await userEvent.type(form.getByLabelText('Kullanıcı adı'), username);
  if (fullName) await userEvent.type(form.getByLabelText('Ad soyad'), fullName);
  if (password) await userEvent.type(form.getByLabelText(/^Parola/), password);
  await userEvent.click(form.getByRole('button', { name: 'Personel ekle' }));
}

async function clickIn(username: string, name: string) {
  await userEvent.click((await row(username)).getByRole('button', { name }));
}

async function savePin(pin: string, repeat = pin) {
  const form = await pinSection();
  await userEvent.type(form.getByLabelText('Yeni PIN (4 rakam)'), pin);
  await userEvent.type(form.getByLabelText('Yeni PIN (tekrar)'), repeat);
  await userEvent.click(form.getByRole('button', { name: "PIN'i kaydet" }));
}

/** Sunucuya giden gövdeleri toplar. */
function recordBodies(method: 'post' | 'patch' | 'put', path: string, response: () => Response) {
  const sent: unknown[] = [];
  server.use(http[method](path, async ({ request }) => {
    sent.push(await request.json());
    return response();
  }));
  return sent;
}

beforeEach(() => server.use(...createStaffHandlers()));
afterEach(() => sessionStorage.clear());

describe('Yönetim · personel hesapları (Bölüm 5.4)', () => {
  it('B5.4 · Yönetim ana sayfasından personele gidilir', async () => {
    // Verilen: yönetici yönetim ana sayfasında
    open('/yonetim');

    // Ne zaman: "Personel ve onay PIN'i"ne basar
    await userEvent.click(await screen.findByRole('link', { name: "Personel ve onay PIN'i" }));

    // O zaman
    expect(await screen.findByRole('listitem', { name: 'kasa1' })).toBeInTheDocument();
  });

  it('Bölüm 6 · Kasiyer personel ekranında "Erişim yok" görür', async () => {
    // Verilen: kasiyer giriş yapmış
    // Ne zaman: personel adresini açar
    open(STAFF, 'kasa1');

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it('B5.4 · Personelin kullanıcı adı ve rolü yazar', async () => {
    // Verilen: kasa1 bir kasiyer
    // Ne zaman: yönetici personel ekranını açar
    open();

    // O zaman
    expect((await row('kasa1')).getByText('kasa1 · Kasiyer')).toBeInTheDocument();
  });

  it('B5.4 · Eklenen personel listede görünür', async () => {
    // Verilen: kasa2 yok
    open();

    // Ne zaman: yönetici kasa2'yi ekler
    await add();

    // O zaman
    expect(await screen.findByRole('listitem', { name: 'kasa2' })).toBeInTheDocument();
  });

  it('B5.4 · Seçilen rolle eklenir', async () => {
    // Verilen: ekleme alanında garson seçili
    open();
    await userEvent.selectOptions((await addSection()).getByLabelText('Rol'), 'Garson');

    // Ne zaman: yönetici garson2'yi ekler
    await add({ username: 'garson2' });

    // O zaman
    expect((await row('garson2')).getByText('garson2 · Garson')).toBeInTheDocument();
  });

  it('B5.4 · Personel eklenince parola alanı boşalır', async () => {
    // Verilen: kasa2 yok
    open();

    // Ne zaman: yönetici kasa2'yi ekler
    await add();
    await screen.findByRole('listitem', { name: 'kasa2' });

    // O zaman
    expect((await addSection()).getByLabelText(/^Parola/)).toHaveValue('');
  });

  it.each([
    ['kısa kullanıcı adı', { username: 'ab' }, 'Kullanıcı adı 3–32 karakter olmalı'],
    ['boşluklu kullanıcı adı', { username: 'kasa 2' }, 'Kullanıcı adı 3–32 karakter olmalı'],
    ['Türkçe harfli kullanıcı adı', { username: 'ayşe' }, 'Kullanıcı adı 3–32 karakter olmalı'],
    ['boş ad', { fullName: '' }, 'Ad soyad yazın.'],
    ['7 karakterlik parola', { password: '1234567' }, 'Parola en az 8 karakter olmalı.'],
  ])('B1.3 · Sınır dışındaki bilgi gönderilmez: %s', async (_name, values, message) => {
    // Verilen: sunucu her bilgiyi kabul ederdi; hata yalnızca ekrandan gelebilir
    server.use(http.post('/api/staff', () => HttpResponse.json(cashier, { status: 201 })));
    open();

    // Ne zaman: yönetici geçersiz bilgiyle ekler
    await add(values);

    // O zaman
    expect(await alert()).toHaveTextContent(message);
  });

  it('B1.3 · 8 karakterlik parola kabul edilir', async () => {
    // Verilen: kasa2 yok
    open();

    // Ne zaman: yönetici 8 karakterlik parolayla ekler
    await add({ password: '12345678' });

    // O zaman
    expect(await screen.findByRole('listitem', { name: 'kasa2' })).toBeInTheDocument();
  });

  it('B5.4 · Kullanılan kullanıcı adı eklenemez (409 DUPLICATE_VALUE)', async () => {
    // Verilen: kasa1 var
    open();

    // Ne zaman: yönetici yeniden kasa1 ekler
    await add({ username: 'kasa1' });

    // O zaman
    expect(await alert()).toHaveTextContent('Bu kullanıcı adı kullanılıyor.');
  });

  it('B5.4 · Personelin adı değiştirilir', async () => {
    // Verilen: kasa1'in adı Ayşe Kaya
    open();
    await clickIn('kasa1', 'Düzenle');
    const name = (await row('kasa1')).getByLabelText('Ad soyad');

    // Ne zaman: yönetici adını değiştirir
    await userEvent.clear(name);
    await userEvent.type(name, 'Ayşe Demir');
    await clickIn('kasa1', 'Kaydet');

    // O zaman
    expect(await screen.findByRole('heading', { name: 'Ayşe Demir' })).toBeInTheDocument();
  });

  it('B5.4 · Boş bırakılan yeni parola gönderilmez', async () => {
    // Verilen: kasa1 düzenleniyor
    const sent = recordBodies('patch', '/api/staff/2', () => HttpResponse.json(cashier));
    open();
    await clickIn('kasa1', 'Düzenle');

    // Ne zaman: yönetici parola yazmadan kaydeder
    await clickIn('kasa1', 'Kaydet');

    // O zaman
    await waitFor(() => expect(sent).toEqual([{ fullName: 'Ayşe Kaya', role: 'Cashier' }]));
  });

  it('B5.4 · Yeni parola yazılırsa parola sıfırlanır', async () => {
    // Verilen: kasa1 düzenleniyor
    const sent = recordBodies('patch', '/api/staff/2', () => HttpResponse.json(cashier));
    open();
    await clickIn('kasa1', 'Düzenle');

    // Ne zaman: yönetici yeni parola yazıp kaydeder
    await userEvent.type((await row('kasa1')).getByLabelText(/^Yeni parola/), 'yeni-parola');
    await clickIn('kasa1', 'Kaydet');

    // O zaman
    await waitFor(() =>
      expect(sent).toEqual([{ fullName: 'Ayşe Kaya', role: 'Cashier', newPassword: 'yeni-parola' }]));
  });

  it('B5.4 · Hesap kapatılır', async () => {
    // Verilen: kasa1 açık
    open();

    // Ne zaman: yönetici hesabı kapatır
    await clickIn('kasa1', 'Hesabı kapat');

    // O zaman
    expect(await screen.findByText('kasa1 · Kasiyer · Kapalı')).toBeInTheDocument();
  });

  it('B5.4 · Kapalı hesap yeniden açılır', async () => {
    // Verilen: kasa1 kapatılmış
    open();
    await clickIn('kasa1', 'Hesabı kapat');
    await screen.findByText('kasa1 · Kasiyer · Kapalı');

    // Ne zaman: yönetici hesabı açar
    await clickIn('kasa1', 'Hesabı aç');

    // O zaman
    expect(await screen.findByText('kasa1 · Kasiyer')).toBeInTheDocument();
  });

  it('B5.4 · Yönetici kendi hesabını kapatamaz', async () => {
    // Verilen: yönetici giriş yapmış
    // Ne zaman: personel ekranını açar
    open();

    // O zaman
    expect((await row('yonetici')).queryByRole('button', { name: 'Hesabı kapat' })).not.toBeInTheDocument();
  });

  it('B5.4 · Yönetici kendi rolünü değiştiremez', async () => {
    // Verilen: yönetici giriş yapmış
    open();

    // Ne zaman: kendi hesabını düzenler
    await clickIn('yonetici', 'Düzenle');

    // O zaman
    expect((await row('yonetici')).queryByLabelText('Rol')).not.toBeInTheDocument();
  });

  it.each([
    [400, 'VALIDATION_FAILED', 'Bilgiler geçersiz'],
    [403, 'FORBIDDEN_ROLE', 'Personel bilgilerini değiştirme yetkiniz yok.'],
    [404, 'NOT_FOUND', 'Personel bulunamadı.'],
    [500, undefined, 'Değişiklik doğrulanamadı'],
  ])('B5.4 · Değişiklik kabul edilmezse nedeni yazar (%s %s)', async (status, code, message) => {
    // Verilen: sunucu değişikliği kabul etmiyor
    server.use(http.patch('/api/staff/2', () => problem(status, code)));
    open();

    // Ne zaman: yönetici kasa1'in hesabını kapatır
    await clickIn('kasa1', 'Hesabı kapat');

    // O zaman
    expect(await alert()).toHaveTextContent(message);
  });

  it('B5.4 · Yanıtı kaybolan ekleme yapıldıysa liste bunu gösterir', async () => {
    // Verilen: kasa2 eklendi ama yanıtı ulaşmadı
    server.use(http.post('/api/staff', () => {
      server.use(http.get('/api/staff', () => HttpResponse.json([{ ...cashier, id: 9, username: 'kasa2' }])));
      return HttpResponse.error();
    }));
    open();

    // Ne zaman: yönetici kasa2'yi ekler
    await add();

    // O zaman
    expect(await screen.findByRole('listitem', { name: 'kasa2' })).toBeInTheDocument();
  });

  it('B5.4 · Yüklenemeyen personel tekrar denenebilir', async () => {
    // Verilen: personel yüklenemedi
    server.use(http.get('/api/staff', () => problem(500), { once: true }));
    open();

    // Ne zaman: yönetici tekrar dener
    await userEvent.click(await screen.findByRole('button', { name: 'Tekrar dene' }));

    // O zaman
    expect(await screen.findByRole('listitem', { name: 'kasa1' })).toBeInTheDocument();
  });
});

describe("Yönetim · onay PIN'i (Bölüm 4, madde 38)", () => {
  it('B4-M38 · Yazılan PIN sunucuya gönderilir', async () => {
    // Verilen: yönetici personel ekranında
    const sent = recordBodies('put', '/api/staff/me/approval-pin', () => new HttpResponse(null, { status: 204 }));
    open();

    // Ne zaman: 4826 PIN'ini kaydeder
    await savePin('4826');

    // O zaman
    await waitFor(() => expect(sent).toEqual([{ pin: '4826' }]));
  });

  it('B4-M38 · PIN kaydedilince bildirilir', async () => {
    // Verilen: yönetici personel ekranında
    open();

    // Ne zaman: PIN'ini kaydeder
    await savePin('4826');

    // O zaman
    expect(await screen.findByText('PIN kaydedildi.')).toBeInTheDocument();
  });

  it('B4-M38 · Kaydedilen PIN ekranda kalmaz', async () => {
    // Verilen: yönetici personel ekranında
    open();

    // Ne zaman: PIN'ini kaydeder
    await savePin('4826');
    await screen.findByText('PIN kaydedildi.');

    // O zaman
    expect((await pinSection()).getByLabelText('Yeni PIN (4 rakam)')).toHaveValue('');
  });

  it.each(['123', '12a4'])('B1.3 · 4 rakam olmayan PIN ("%s") kabul edilmez', async (pin) => {
    // Verilen: sunucu her PIN'i kabul ederdi; hata yalnızca ekrandan gelebilir
    server.use(http.put('/api/staff/me/approval-pin', () => new HttpResponse(null, { status: 204 })));
    open();

    // Ne zaman: yönetici PIN'i yazar
    await savePin(pin);

    // O zaman
    expect(await alert()).toHaveTextContent('PIN 4 rakam olmalı.');
  });

  it('B4-M38 · İki PIN farklıysa kaydedilmez', async () => {
    // Verilen: yönetici personel ekranında
    open();

    // Ne zaman: tekrarını farklı yazar
    await savePin('4826', '4862');

    // O zaman
    expect(await alert()).toHaveTextContent('İki PIN aynı değil.');
  });

  it('B4-M38 · PIN kaydedilemezse nedeni yazar', async () => {
    // Verilen: sunucuya ulaşılamıyor
    server.use(http.put('/api/staff/me/approval-pin', () => HttpResponse.error()));
    open();

    // Ne zaman: yönetici PIN'ini kaydeder
    await savePin('4826');

    // O zaman
    expect(await alert()).toHaveTextContent('Sunucuya ulaşılamadı.');
  });
});
