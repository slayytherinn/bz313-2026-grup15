import { render, screen } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';
import { StrictMode } from 'react';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { apiRequest } from '../../shared/api/client';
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

  it('Geçerli QR koduyla masa oturumu açılır', async () => {
    renderMenu(TABLE_7_QR_KEY);
    expect(await screen.findByText('Masa 7')).toBeInTheDocument();
  });

  it('Geçersiz QR kodunda hata gösterilir', async () => {
    renderMenu('invalid');
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Masa bulunamadı.'
    );
  });
    it('H1 · Oturum isteği tekrarlanmaz', async () => {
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

    render(
      <StrictMode>
        <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
          <Routes>
            <Route path="/masa/:qrKey" element={<MenuPage />} />
          </Routes>
        </MemoryRouter>
      </StrictMode>
    );

    await screen.findByText('Masa 7');
    expect(count).toBe(1);
  });

  it('H1 · Masa tokeni isteğe eklenir', async () => {
    server.use(
      http.get('/api/test-session', ({ request }) => {
        return HttpResponse.json({
          token: request.headers.get('Authorization'),
        });
      })
    );

    renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');

    const result = await apiRequest<{ token: string }>('/test-session');
    expect(result.token).toBe('Bearer mock-table-token-7');
  });
});