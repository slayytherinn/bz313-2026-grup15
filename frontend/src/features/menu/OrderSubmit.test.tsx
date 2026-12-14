import { render, screen, fireEvent } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';

function renderMenu() {
  render(
    <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
      <Routes>
        <Route path="/masa/:qrKey" element={<MenuPage />} />
      </Routes>
    </MemoryRouter>
  );
}

async function addSoup() {
  const buttons = await screen.findAllByRole('button', {
    name: 'Mercimek Çorbası – Sepete Ekle',
  });
  fireEvent.click(buttons[0]);
}

async function submit() {
  fireEvent.click(await screen.findByRole('button', {
    name: 'Siparişi Gönder',
  }));
}

describe('Sipariş gönderme (H2)', () => {
  beforeEach(() => changeLanguage('tr'));

  it('H2 AC2 ve AC4 · Sipariş gönderilir', async () => {
    renderMenu();
    await addSoup();
    await addSoup();
    fireEvent.click(screen.getByRole('button', {
      name: 'Ayran – Sepete Ekle',
    }));
    expect(screen.getByText('215,00 TL')).toBeInTheDocument();
    await submit();
    expect(await screen.findByText('Onay bekleniyor'))
      .toBeInTheDocument();
    expect(screen.getByText('Sepetiniz boş.')).toBeInTheDocument();
  });

  it('H2 AC3 · Boş sepet gönderilemez', async () => {
    let requests = 0;
    server.use(http.post('/api/public/orders', () => {
      requests++;
      return HttpResponse.json({}, { status: 201 });
    }));
    renderMenu();
    await submit();
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Sepetiniz boş. Lütfen ürün ekleyin.'
    );
    expect(requests).toBe(0);
  });

  it('Tekrar gönderimde aynı anahtar kullanılır', async () => {
    const keys: (string | null)[] = [];
    server.use(http.post('/api/public/orders', ({ request }) => {
      keys.push(request.headers.get('Idempotency-Key'));
      if (keys.length === 1) return HttpResponse.error();
      return HttpResponse.json({
        id: 42, tableNo: 7, billId: 310,
        status: 'PendingApproval', total: 90,
      }, { status: 201 });
    }));
    renderMenu();
    await addSoup();
    await submit();
    await screen.findByRole('alert');
    await submit();
    await screen.findByText('Onay bekleniyor');
    expect(keys).toHaveLength(2);
    expect(keys[0]).toBeTruthy();
    expect(keys[0]).toBe(keys[1]);
  });

  it.each([
    ['EMPTY_CART', 400, 'Sepetiniz boş.'],
    ['TABLE_SESSION_REQUIRED', 401, 'Masa oturumunuz sona erdi.'],
    ['PRODUCT_UNAVAILABLE', 409, 'Sepetinizde satılamayan ürün var.'],
    ['INGREDIENT_NOT_REMOVABLE', 409, 'Seçilen malzeme çıkarılamaz.'],
    ['BUSINESS_DAY_CLOSED', 409, 'Restoran şu anda sipariş almıyor.'],
  ] as const)('%s hata mesajı gösterilir', async (code, status, message) => {
    server.use(http.post('/api/public/orders', () =>
      HttpResponse.json({ code }, { status })
    ));
    renderMenu();
    await addSoup();
    await submit();
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });
});