import { StrictMode } from 'react';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { server } from '../../mocks/server';
import { apiRequest } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';

function renderMenu(qrKey: string) {
  return render(
    <MemoryRouter initialEntries={[`/masa/${qrKey}`]}>
      <Routes>
        <Route path="/masa/:qrKey" element={<MenuPage />} />
      </Routes>
    </MemoryRouter>
  );
}

describe('Masa oturumu (H1)', () => {
  beforeEach(() => changeLanguage('tr'));

  it('H1 · Geçerli QR koduyla masa oturumu açılır', async () => {
    // Verilen: Geçerli QR kodu
    const qrKey = TABLE_7_QR_KEY;

    // Ne zaman: Menü sayfası açılır
    renderMenu(qrKey);

    // O zaman: Masa numarası gösterilir
    expect(await screen.findByText('Masa 7')).toBeInTheDocument();
  });

  it('H1 · Geçersiz QR kodunda hata gösterilir', async () => {
    // Verilen: Geçersiz QR kodu
    const qrKey = 'invalid';

    // Ne zaman: Menü sayfası açılır
    renderMenu(qrKey);

    // O zaman: Hata mesajı gösterilir
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Masa bulunamadı.'
    );
  });

  it('H1 · Oturum isteği tekrarlanmaz', async () => {
    // Verilen: Geçerli QR kodu ve sahte API
    let count = 0;

    server.use(
      http.post('/api/public/sessions', () => {
        count++;
        return HttpResponse.json({
          tableSessionToken: 'mock-table-token-7',
          tableId: 7,
          tableNo: 7,
          expiresAt: new Date(Date.now() + 10800000).toISOString(),
        });
      })
    );

    // Ne zaman: Sayfa StrictMode ile açılır
    render(
      <StrictMode>
        <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
          <Routes>
            <Route path="/masa/:qrKey" element={<MenuPage />} />
          </Routes>
        </MemoryRouter>
      </StrictMode>
    );

    // O zaman: Oturum isteği yalnızca bir kez gönderilir
    await screen.findByText('Masa 7');
    expect(count).toBe(1);
  });

  it('H1 · Masa tokeni isteğe eklenir', async () => {
    // Verilen: Geçerli masa oturumu
    server.use(
      http.get('/api/test-session', ({ request }) => {
        return HttpResponse.json({
          token: request.headers.get('Authorization'),
        });
      })
    );

    renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');

    // Ne zaman: API isteği gönderilir
    const result = await apiRequest<{ token: string }>('/test-session');

    // O zaman: Masa tokeni Authorization başlığında gönderilir
    expect(result.token).toBe('Bearer mock-table-token-7');
  });
});