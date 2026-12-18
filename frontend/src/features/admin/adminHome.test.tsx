import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { saveSession } from '../auth/session';

function openAsManager(path: string) {
  saveSession({
    accessToken: 'mock-token-1',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 1, username: 'yonetici', fullName: 'Yönetici', role: 'Manager' },
  });
  render(<MemoryRouter initialEntries={[path]}><AppRoutes /></MemoryRouter>);
}

describe('Yönetim ana sayfası', () => {
  afterEach(() => sessionStorage.clear());

  it('B5 · "Kategoriler" bağlantısı kategori yönetimini açar', async () => {
    // Verilen: yönetici yönetim ana sayfasında
    openAsManager('/yonetim');

    // Ne zaman: "Kategoriler"e basar
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Kategoriler' }));

    // O zaman: kategori yönetimi açılır
    expect(await screen.findByRole('table', { name: 'Kategori Yönetimi' })).toBeInTheDocument();
  });

  it('B5 · Kategori yönetiminden yönetim ana sayfasına dönülür', async () => {
    // Verilen: yönetici kategori yönetiminde
    openAsManager('/yonetim/kategoriler');

    // Ne zaman: "← Yönetim"e basar
    await userEvent.setup().click(await screen.findByRole('link', { name: '← Yönetim' }));

    // O zaman: yönetim ana sayfası açılır
    expect(await screen.findByRole('heading', { name: 'Yönetim' })).toBeInTheDocument();
  });
});
