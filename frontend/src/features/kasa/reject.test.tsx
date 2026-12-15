import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { pendingOrder } from '../../mocks/data';
import { server } from '../../mocks/server';
import { saveSession } from '../auth/session';

const REJECT = '/api/orders/:id/reject';

/** Kasiyer kasa ekranını açar ve Masa 7'nin siparişinde "Reddet"e basar. */
async function openRejectForm() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
  render(
    <MemoryRouter initialEntries={['/kasa']}>
      <AppRoutes />
    </MemoryRouter>,
  );
  await userEvent.click(await screen.findByRole('button', { name: 'Reddet' }));
}

const masa7 = () => screen.queryByRole('article', { name: 'Masa 7' });
const reasonField = () => screen.getByRole('textbox', { name: 'Ret nedeni' });
const confirm = () => userEvent.click(screen.getByRole('button', { name: 'Siparişi reddet' }));

async function rejectWith(reason: string) {
  await userEvent.type(reasonField(), reason);
  await confirm();
}

/** Sunucuya giden ret isteklerini toplar. */
function recordRejections() {
  const sent: unknown[] = [];
  server.use(http.post(REJECT, async ({ params, request }) => {
    sent.push({ id: params.id, body: await request.json() });
    return HttpResponse.json({ ...pendingOrder, status: 'Rejected' });
  }));
  return sent;
}

function rejectionFails(status: number, code?: string) {
  server.use(http.post(REJECT, () => HttpResponse.json({ status, code }, { status })));
}

describe('Kasa · sipariş reddetme (H3)', () => {
  afterEach(() => sessionStorage.clear());

  it('H3 AC2 · Ret, yazılan nedenle sunucuya gönderilir', async () => {
    // Verilen: kasiyer "Reddet"e bastı
    const sent = recordRejections();
    await openRejectForm();

    // Ne zaman: nedeni yazıp reddeder
    await rejectWith('  Ayran kalmadı ');

    // O zaman: neden, kenar boşlukları olmadan gider
    await waitFor(() =>
      expect(sent).toEqual([{ id: String(pendingOrder.id), body: { reason: 'Ayran kalmadı' } }]),
    );
  });

  it('H3 AC2 · Reddedilen sipariş bekleyenler listesinden çıkar', async () => {
    // Verilen
    await openRejectForm();

    // Ne zaman
    await rejectWith('Ayran kalmadı');

    // O zaman
    expect(await screen.findByText('Onay bekleyen sipariş yok.')).toBeInTheDocument();
  });

  it('H3 · "Reddet" neden yazılmadan siparişi reddetmez', async () => {
    // Verilen
    const sent = recordRejections();

    // Ne zaman: kasiyer yalnızca "Reddet"e basar
    await openRejectForm();

    // O zaman: istek gitmez, neden istenir
    expect(sent).toEqual([]);
    expect(reasonField()).toHaveFocus();
  });

  it('Sözleşme B1.3 · 3 karakterden kısa neden gönderilmez, uyarı gösterilir', async () => {
    // Verilen
    const sent = recordRejections();
    await openRejectForm();

    // Ne zaman: boşluklarla uzatılmış iki harf yazılır
    await rejectWith(' ab  ');

    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Neden en az 3 karakter olmalı.');
    expect(sent).toEqual([]);
  });

  it('Sözleşme B1.3 · Neden 200 karakterden uzun yazılamaz', async () => {
    // Verilen
    await openRejectForm();

    // Ne zaman: 201 karakter yapıştırılır
    await userEvent.click(reasonField());
    await userEvent.paste('a'.repeat(201));

    // O zaman
    expect(reasonField()).toHaveValue('a'.repeat(200));
  });

  it('H3 · "Vazgeç" onay düğmesini geri getirir, sipariş listede kalır', async () => {
    // Verilen
    await openRejectForm();

    // Ne zaman
    await userEvent.click(screen.getByRole('button', { name: 'Vazgeç' }));

    // O zaman
    expect(screen.getByRole('button', { name: 'Onayla' })).toBeInTheDocument();
    expect(masa7()).toBeInTheDocument();
  });

  it('H3 · Ret sürerken düğmeye yeniden basılamaz', async () => {
    // Verilen: sunucunun yanıtı gecikiyor
    server.use(http.post(REJECT, () => new Promise<never>(() => {})));
    await openRejectForm();

    // Ne zaman
    await rejectWith('Ayran kalmadı');

    // O zaman
    expect(screen.getByRole('button', { name: 'Siparişi reddet' })).toBeDisabled();
  });

  it('H3 · Reddedilecek sipariş zaten sonuçlanmışsa listeden çıkar ve bildirilir (409 ORDER_NOT_PENDING)', async () => {
    // Verilen: siparişi başka bir kasa onayladı
    rejectionFails(409, 'ORDER_NOT_PENDING');
    await openRejectForm();

    // Ne zaman
    await rejectWith('Ayran kalmadı');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Masa 7 siparişi zaten sonuçlanmış');
    expect(masa7()).not.toBeInTheDocument();
  });

  it('H3 · Sunucu reddi kabul etmezse hata gösterilir, yazılan neden silinmez (403 FORBIDDEN_ROLE)', async () => {
    // Verilen
    rejectionFails(403, 'FORBIDDEN_ROLE');
    await openRejectForm();

    // Ne zaman
    await rejectWith('Ayran kalmadı');

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Sipariş reddedilemedi');
    expect(reasonField()).toHaveValue('Ayran kalmadı');
  });

  it('H3 · "Vazgeç" ret hatasını da kaldırır', async () => {
    // Verilen: ret başarısız oldu, hata görünüyor
    rejectionFails(403, 'FORBIDDEN_ROLE');
    await openRejectForm();
    await rejectWith('Ayran kalmadı');
    await screen.findByRole('alert');

    // Ne zaman
    await userEvent.click(screen.getByRole('button', { name: 'Vazgeç' }));

    // O zaman
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H3 AC3 · Oturumu geçersiz olan reddedemez, giriş sayfası açılır (401)', async () => {
    // Verilen: ekran açıkken oturum geçersiz oldu
    rejectionFails(401);
    await openRejectForm();

    // Ne zaman
    await rejectWith('Ayran kalmadı');

    // O zaman
    expect(await screen.findByRole('button', { name: 'Giriş yap' })).toBeInTheDocument();
  });
});
