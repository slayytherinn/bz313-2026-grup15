import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { changeLanguage } from '../shared/i18n/setup';
import { AppRoutes } from './AppRoutes';

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

describe('Sayfa yolları', () => {
  afterEach(() => changeLanguage('tr'));

  it('Bilinmeyen adreste "bulunamadı" mesajı gösterilir', () => {
    // Verilen: uygulamada olmayan bir adres
    // Ne zaman: o adres açılır
    renderAt('/olmayan-sayfa');

    // O zaman: sayfanın bulunamadığı yazar
    expect(screen.getByText('Aradığınız sayfa bulunamadı.')).toBeInTheDocument();
  });

  it('H1 · QR adresi (/masa/<qrKey>) bir sayfaya karşılık gelir', () => {
    // Verilen: Masa 7'nin QR adresi
    // Ne zaman: o adres açılır
    renderAt('/masa/k7Qm2xR9vLp4Tn8wYb3Hs1');

    // O zaman: "bulunamadı" mesajı çıkmaz
    expect(screen.queryByText('Aradığınız sayfa bulunamadı.')).not.toBeInTheDocument();
  });

  it('H12 · Dil değişince arayüz metni değişir', async () => {
    // Verilen: dil İngilizce seçilmiş
    await changeLanguage('en');

    // Ne zaman: bir sayfa açılır
    renderAt('/olmayan-sayfa');

    // O zaman: metin İngilizcedir
    expect(screen.getByText('The page you are looking for was not found.')).toBeInTheDocument();
  });
});
