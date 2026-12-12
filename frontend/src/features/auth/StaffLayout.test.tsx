import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { changeLanguage } from '../../shared/i18n/setup';
import { loadSession, saveSession } from './session';

function CurrentPath() {
  return <span data-testid="path">{useLocation().pathname}</span>;
}

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
      <CurrentPath />
    </MemoryRouter>,
  );
}

function signedInAsCashier() {
  saveSession({
    accessToken: 'mock-token-2',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
  });
}

describe('Personel üst çubuğu (H14)', () => {
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H14 · Üst çubukta bölüm, giriş yapan kişinin adı ve rolü görünür', async () => {
    signedInAsCashier();
    renderAt('/kasa');
    expect(await screen.findByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
    expect(screen.getByText('· Kasa', { exact: false })).toBeInTheDocument();
  });

  it('H14 · "Erişim yok" ekranında da kim olduğu görünür', async () => {
    signedInAsCashier();
    renderAt('/yonetim');
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
    expect(screen.getByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
  });

  it('H14 · Çıkış yapınca oturum silinir ve giriş adresine gidilir', async () => {
    signedInAsCashier();
    renderAt('/kasa');
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Çıkış yap' }));
    await waitFor(() => expect(screen.getByTestId('path').textContent).toBe('/giris'));
    expect(loadSession()).toBeNull();
  });

  it('H12 · Üst çubuktaki dil seçimiyle rol ve düğme metinleri değişir', async () => {
    signedInAsCashier();
    renderAt('/kasa');
    await userEvent.setup().click(await screen.findByRole('button', { name: 'EN' }));
    expect(await screen.findByText('Ayşe Kaya · Cashier')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument();
  });
});
