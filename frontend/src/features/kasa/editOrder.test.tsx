import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder, staff } from '../../mocks/data';
import { createOrderHandlers } from '../../mocks/handlers/orders';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import { saveSession } from '../auth/session';

/** Kasa ekranını açar: Masa 7'nin onay bekleyen siparişi, 2 Mercimek (90 TL) + 1 Ayran (35 TL) = 215 TL. */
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
  await screen.findByRole('article', { name: 'Masa 7' });
}

const button = (name: string) => screen.getByRole('button', { name });
const click = (name: string) => userEvent.click(button(name));
const card = () => within(screen.getByRole('article', { name: 'Masa 7' }));

async function openEditor() {
  await openKasa();
  await click('Düzelt');
}

async function save(reason = 'Müşteri ayranı istemedi.') {
  await userEvent.type(screen.getByRole('textbox', { name: 'Düzeltme nedeni' }), reason);
  await click('Düzeltmeyi kaydet');
}

/** Sunucuya giden düzeltme isteklerini toplar. */
function recordEdits() {
  const sent: unknown[] = [];
  server.use(http.put('/api/orders/:id/items', async ({ params, request }) => {
    sent.push({ id: params.id, body: await request.json() });
    return HttpResponse.json(pendingOrder);
  }));
  return sent;
}

const editFails = (reply: () => Response) => server.use(http.put('/api/orders/:id/items', reply));
const problem = (status: number, code?: string) => HttpResponse.json({ status, code }, { status });

describe('Kasa · onay bekleyen siparişi düzeltme (H10)', () => {
  beforeEach(() => server.use(...createOrderHandlers()));
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H10 · Yalnızca değişen satırlar, yeni adet ve nedenle gönderilir', async () => {
    // Verilen: 2 Mercimek, 1 Ayran
    const sent = recordEdits();
    await openEditor();

    // Ne zaman: kasiyer Ayranı çıkarıp nedenini yazar
    await click('Ayran azalt');
    await save('  Müşteri ayranı istemedi. ');

    // O zaman
    await waitFor(() => expect(sent).toEqual([
      { id: '42', body: { items: [{ orderItemId: 5002, quantity: 0 }], reason: 'Müşteri ayranı istemedi.' } },
    ]));
  });

  it('H10 · Düzeltmeden sonra kartta sunucudan gelen yeni toplam görünür', async () => {
    // Verilen: toplam 215 TL
    await openEditor();

    // Ne zaman: kasiyer Ayranı çıkarır
    await click('Ayran azalt');
    await save();

    // O zaman
    const total = await waitFor(() => card().getByText('Toplam Tutar:').nextElementSibling);
    await waitFor(() => expect(total).toHaveTextContent('180,00 TL'));
  });

  it('H10 · Düzeltme kaydedilince form kapanır', async () => {
    // Verilen: form açık
    await openEditor();

    // Ne zaman: kasiyer adedi artırıp kaydeder
    await click('Ayran artır');
    await save();

    // O zaman
    expect(await screen.findByRole('button', { name: 'Onayla' })).toBeInTheDocument();
  });

  it('H10 · Önceden çıkarılmış ürün düzeltilemez', async () => {
    // Verilen: Ayran önceki düzeltmede çıkarıldı
    const items = [pendingOrder.items[0], { ...pendingOrder.items[1], isCancelled: true }];
    server.use(http.get('/api/orders', () => HttpResponse.json([{ ...pendingOrder, items, total: 180 }])));

    // Ne zaman: kasiyer "Düzelt"e basar
    await openEditor();

    // O zaman
    expect(screen.queryByRole('button', { name: 'Ayran artır' })).not.toBeInTheDocument();
  });

  it('H10 · Adet değişmeden kaydedilemez', async () => {
    // Verilen: onay bekleyen sipariş var
    // Ne zaman: kasiyer formu açar, adetlere dokunmaz
    await openEditor();

    // O zaman
    expect(button('Düzeltmeyi kaydet')).toBeDisabled();
  });

  it('H10 · Neden yazılmadan gönderilmez', async () => {
    // Verilen: Ayran çıkarıldı
    await openEditor();
    await click('Ayran azalt');

    // Ne zaman: kasiyer nedeni yazmadan kaydeder
    await click('Düzeltmeyi kaydet');

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Neden en az 3 karakter olmalı.');
  });

  it('H10 · Bütün ürünler çıkarılamaz, ret önerilir', async () => {
    // Verilen: 2 Mercimek, 1 Ayran
    await openEditor();

    // Ne zaman: kasiyer hepsini 0 yapar
    await click('Ayran azalt');
    await click('Mercimek Çorbası azalt');
    await click('Mercimek Çorbası azalt');

    // O zaman
    expect(screen.getByText('Bütün ürünler çıkarılamaz; bunun için siparişi reddedin.')).toBeInTheDocument();
  });

  it('H10 · Bütün ürünler 0 iken kaydedilemez', async () => {
    // Verilen: 2 Mercimek, 1 Ayran
    await openEditor();

    // Ne zaman: kasiyer hepsini 0 yapar
    await click('Ayran azalt');
    await click('Mercimek Çorbası azalt');
    await click('Mercimek Çorbası azalt');

    // O zaman
    expect(button('Düzeltmeyi kaydet')).toBeDisabled();
  });

  it('H10 · Bir üründen 20 adetten fazlası yazılamaz', async () => {
    // Verilen: siparişte 20 Ayran var
    const items = [pendingOrder.items[0], { ...pendingOrder.items[1], quantity: 20, lineTotal: 700 }];
    server.use(http.get('/api/orders', () => HttpResponse.json([{ ...pendingOrder, items, total: 880 }])));

    // Ne zaman: kasiyer "Düzelt"e basar
    await openEditor();

    // O zaman
    expect(button('Ayran artır')).toBeDisabled();
  });

  it('H10 · Vazgeçilince sipariş değişmez', async () => {
    // Verilen: Ayran 0 yapıldı, kaydedilmedi
    await openEditor();
    await click('Ayran azalt');

    // Ne zaman: kasiyer vazgeçer
    await click('Vazgeç');

    // O zaman
    expect(card().getByText('215,00 TL')).toBeInTheDocument();
  });

  it('H10 · Sipariş bu arada sonuçlandıysa bildirilir (409 ORDER_NOT_EDITABLE)', async () => {
    // Verilen: sipariş başka kasada reddedildi
    await openEditor();
    editFails(() => problem(409, 'ORDER_NOT_EDITABLE'));

    // Ne zaman: kasiyer düzeltmeyi kaydeder
    await click('Ayran azalt');
    await save();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Masa 7 siparişi zaten sonuçlanmış; liste yenilendi.');
  });

  it.each([
    ['Ürünler bu arada değiştiyse (400)', () => problem(400, 'VALIDATION_FAILED'), 'Kabul edilmedi:'],
    ['Toplam ödenenin altına düşecekse (409)', () => problem(409, 'TOTAL_BELOW_PAID'), 'Önce ödeme iptal edilmeli.'],
    ['Hesabın yetkisi yoksa (403)', () => problem(403, 'FORBIDDEN_ROLE'), 'Siparişi değiştirme yetkiniz yok.'],
    ['Sunucuya ulaşılamazsa', () => HttpResponse.error(), 'Sunucuya ulaşılamadı.'],
    ['Sunucu hata verirse', () => problem(500), 'Değişiklik doğrulanamadı.'],
  ])('H10 · %s nedeni yazar', async (_name, reply, message) => {
    // Verilen: sunucu düzeltmeyi kaydetmiyor
    await openEditor();
    editFails(reply);

    // Ne zaman: kasiyer düzeltmeyi kaydeder
    await click('Ayran azalt');
    await save();

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it('H10 · Hata olunca yazılan neden silinmez', async () => {
    // Verilen: sunucu hata veriyor
    await openEditor();
    editFails(() => problem(500));

    // Ne zaman: kasiyer düzeltmeyi kaydeder
    await click('Ayran azalt');
    await save('Ayran kalmadı');
    await screen.findByRole('alert');

    // O zaman
    expect(screen.getByRole('textbox', { name: 'Düzeltme nedeni' })).toHaveValue('Ayran kalmadı');
  });

  it.each(['Onayla', 'Düzelt', 'Reddet'])('Bölüm 6 · Garson "%s" düğmesini görmez', async (name) => {
    // Verilen: onay bekleyen sipariş var
    // Ne zaman: garson kasa ekranını açar
    await openKasa('garson1');

    // O zaman
    expect(screen.queryByRole('button', { name })).not.toBeInTheDocument();
  });

  it('H12 · Düzeltme formundaki ürün adı seçili dilde görünür', async () => {
    // Verilen: form açık
    await openEditor();

    // Ne zaman: dil İngilizce yapılır
    await act(() => changeLanguage('en'));

    // O zaman
    expect(within(screen.getByRole('group', { name: 'New quantities' })).getByText('Lentil Soup')).toBeInTheDocument();
  });
});
