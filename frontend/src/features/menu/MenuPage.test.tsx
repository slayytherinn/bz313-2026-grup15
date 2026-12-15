import { StrictMode } from 'react';
import { act, render, screen, waitFor } from '@testing-library/react';
import {
  MemoryRouter,
  Routes,
  Route,
  createMemoryRouter,
  RouterProvider,
} from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { server } from '../../mocks/server';
import { apiRequest } from '../../shared/api/client';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';
import { loadTableSession, saveTableSession } from './session';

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
  beforeEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  afterEach(() => {
    sessionStorage.clear();
  });

  it('H1 · Sayfa yenilenince mevcut oturum korunur', async () => {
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

    const first = renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');
    first.unmount();

    renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');

    expect(count).toBe(1);
    expect(loadTableSession(TABLE_7_QR_KEY)?.tableSessionToken)
      .toBe('mock-table-token-7');
  });

  it('H1 · Süresi dolmuş oturum yeniden açılır', async () => {
    saveTableSession(TABLE_7_QR_KEY, {
      tableSessionToken: 'expired-token',
      tableId: 7,
      tableNo: 7,
      expiresAt: new Date(Date.now() - 1000).toISOString(),
    });

    renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');

    expect(loadTableSession(TABLE_7_QR_KEY)?.tableSessionToken)
      .toBe('mock-table-token-7');
  });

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

  it('H1 · Geçersiz masa tokeni oturumu kapatır', async () => {
    // Verilen: Açık masa oturumu
    renderMenu(TABLE_7_QR_KEY);
    await screen.findByText('Masa 7');

    server.use(
      http.get('/api/test-session', () =>
        HttpResponse.json(
          { code: 'TABLE_SESSION_REQUIRED' },
          { status: 401 }
        )
      )
    );

    // Ne zaman: Güncel token reddedilir
    await act(async () => {
      await apiRequest('/test-session').catch(() => undefined);
    });

    // O zaman: Oturum kapanır
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Masa oturumunuz sona erdi.'
    );

    expect(screen.queryByText('Masa 7')).not.toBeInTheDocument();
    expect(loadTableSession(TABLE_7_QR_KEY)).toBeNull();
  });

  it('H1 · Eski isteğin 401 yanıtı yeni oturumu kapatmaz', async () => {
    // Verilen: Açık masa oturumu ve bekleyen istek
    let reply!: () => void;

    server.use(
      http.get('/api/yavas', () =>
        new Promise<Response>((resolve) => {
          reply = () =>
            resolve(HttpResponse.json({}, { status: 401 }));
        })
      ),
      http.post('/api/public/sessions', async ({ request }) => {
        const body = await request.json() as { qrKey: string };
        const tableNo = body.qrKey === TABLE_7_QR_KEY ? 7 : 8;

        return HttpResponse.json({
          tableSessionToken: `mock-table-token-${tableNo}`,
          tableId: tableNo,
          tableNo,
          expiresAt: new Date(Date.now() + 10800000).toISOString(),
        });
      })
    );

    const router = createMemoryRouter(
      [{ path: '/masa/:qrKey', element: <MenuPage /> }],
      { initialEntries: [`/masa/${TABLE_7_QR_KEY}`] }
    );

    render(<RouterProvider router={router} />);
    await screen.findByText('Masa 7');

    const oldRequest = apiRequest('/yavas').catch(() => undefined);
    await waitFor(() => expect(reply).toBeDefined());

    // Ne zaman: Yeni oturum açılır ve eski istek 401 döner
    await act(async () => {
      await router.navigate('/masa/table-8');
    });

    await screen.findByText('Masa 8');

    await act(async () => {
      reply();
      await oldRequest;
    });

    // O zaman: Yeni oturum açık kalır
    expect(screen.getByText('Masa 8')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
