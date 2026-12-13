import { render, screen, fireEvent, within } from '@testing-library/react';
import { MemoryRouter, Routes, Route } from 'react-router-dom';
import { TABLE_7_QR_KEY } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { MenuPage } from './MenuPage';

function renderMenu() {
  return render(
    <MemoryRouter initialEntries={[`/masa/${TABLE_7_QR_KEY}`]}>
      <Routes>
        <Route path="/masa/:qrKey" element={<MenuPage />} />
      </Routes>
    </MemoryRouter>
  );
}

describe('Sepet arayüzü (H2)', () => {
  beforeEach(() => changeLanguage('tr'));

  it('H2 AC1 · Sepet ve toplam tutar güncellenir', async () => {
    renderMenu();

    const buttons = await screen.findAllByRole('button', {
      name: 'Mercimek Çorbası – Sepete Ekle',
    });

    fireEvent.click(buttons[0]);
    fireEvent.click(buttons[0]);

    const cart = screen.getByRole('region', { name: 'Sepetim' });
    expect(within(cart).getAllByText('180,00 TL').length).toBeGreaterThan(0);

    fireEvent.click(within(cart).getByRole('button', {
      name: 'Mercimek Çorbası – Azalt',
    }));

    expect(within(cart).getAllByText('90,00 TL').length).toBeGreaterThan(0);

    fireEvent.click(within(cart).getByRole('button', {
      name: 'Mercimek Çorbası – Kaldır',
    }));

    expect(within(cart).getByText('Sepetiniz boş.')).toBeInTheDocument();
  });

  it('B4-M8 · Tükenen ürün sepete eklenemez', async () => {
    renderMenu();
    expect(await screen.findByRole('button', {
      name: 'Künefe – Sepete Ekle',
    })).toBeDisabled();
  });
});