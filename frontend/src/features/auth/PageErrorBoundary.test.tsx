import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../app/AppRoutes';
import { cancellations } from '../../mocks/data';
import { server } from '../../mocks/server';
import { clearSession, saveSession } from './session';

/** Toplamları eksik yanıt; iptaller ekranı bunu çizerken hata verir. */
const { totals, ...withoutTotals } = cancellations;

async function openBrokenPage() {
  render(<MemoryRouter initialEntries={['/yonetim/iptaller?gun=2026-12-15']}><AppRoutes /></MemoryRouter>);
  return screen.findByRole('alert');
}

describe('Çizilirken hata veren sayfa', () => {
  beforeEach(() => {
    vi.spyOn(console, 'error').mockImplementation(() => {}); // React yakalanan hatayı da yazar.
    saveSession({
      accessToken: 'mock-token-1',
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      user: { id: 1, username: 'yonetici', fullName: 'Yönetici', role: 'Manager' },
    });
    server.use(http.get('/api/reports/cancellations', () => HttpResponse.json(withoutTotals)));
  });

  afterEach(() => {
    vi.restoreAllMocks();
    clearSession();
  });

  it('H16 · Eksik iptal yanıtında ekran boşalmaz, uyarı görünür', async () => {
    // Verilen: sunucu iptalleri toplamlar olmadan gönderir
    // Ne zaman: yönetici iptalleri açar
    const alert = await openBrokenPage();

    // O zaman: boş ekran yerine uyarı çıkar, üst çubuk yerinde kalır
    expect(alert).toHaveTextContent('Bu sayfa gösterilemedi.');
    expect(screen.getByRole('button', { name: 'Çıkış yap' })).toBeInTheDocument();
  });

  it('H16 · Uyarıdaki bağlantıyla yönetim ana sayfasına dönülür', async () => {
    // Verilen: iptaller ekranı gösterilememiştir
    await openBrokenPage();

    // Ne zaman: yönetici "Yönetim ekranına dön"e basar
    await userEvent.setup().click(screen.getByRole('link', { name: 'Yönetim ekranına dön' }));

    // O zaman: yönetim ana sayfası açılır, uyarı kalkar
    expect(await screen.findByRole('heading', { name: 'Yönetim' })).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('H16 · "Tekrar dene" sayfayı yeniden yükler', async () => {
    // Verilen: iptaller gösterilememiş, sunucu artık tam yanıt vermektedir
    await openBrokenPage();
    server.use(http.get('/api/reports/cancellations', () => HttpResponse.json({ ...withoutTotals, totals })));

    // Ne zaman: yönetici "Tekrar dene"ye basar
    await userEvent.setup().click(screen.getByRole('button', { name: 'Tekrar dene' }));

    // O zaman: iptaller listelenir
    expect(await screen.findByRole('region', { name: 'İptal edilen siparişler' })).toBeInTheDocument();
  });
});
