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
    renderAt('/olmayan-sayfa');
    expect(screen.getByText('Aradığınız sayfa bulunamadı.')).toBeInTheDocument();
  });

  it('QR adresi (/masa/<qrKey>) bir sayfaya karşılık gelir', () => {
    renderAt('/masa/k7Qm2xR9vLp4Tn8wYb3Hs1');
    expect(screen.queryByText('Aradığınız sayfa bulunamadı.')).not.toBeInTheDocument();
  });

  it('H12 · Dil değişince arayüz metni değişir', async () => {
    await changeLanguage('en');
    renderAt('/olmayan-sayfa');
    expect(screen.getByText('The page you are looking for was not found.')).toBeInTheDocument();
  });
});
