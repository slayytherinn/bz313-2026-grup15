import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { saveSession } from '../auth/session';

describe('Yönetim ana sayfası', () => {
  afterEach(() => sessionStorage.clear());

  it('B5 · "Kategoriler" bağlantısı kategori yönetimini açar', async () => {
    // Verilen: yönetici yönetim ana sayfasında
    saveSession({
      accessToken: 'mock-token-1',
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      user: { id: 1, username: 'yonetici', fullName: 'Yönetici', role: 'Manager' },
    });
    render(<MemoryRouter initialEntries={['/yonetim']}><AppRoutes /></MemoryRouter>);

    // Ne zaman: "Kategoriler"e basar
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Kategoriler' }));

    // O zaman: kategori yönetimi açılır
    expect(await screen.findByRole('table', { name: 'Kategori Yönetimi' })).toBeInTheDocument();
  });
});
