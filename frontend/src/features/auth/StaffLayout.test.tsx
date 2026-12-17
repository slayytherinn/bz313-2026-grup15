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

function signedInAsManager() {
  saveSession({
    accessToken: 'mock-token-1',
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: 1, username: 'yonetici', fullName: 'Yönetici', role: 'Manager' },
  });
}

describe('Personel üst çubuğu (H14)', () => {
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H14 · Üst çubukta bölüm, giriş yapan kişinin adı ve rolü görünür', async () => {
    // Verilen: kasiyer giriş yapmış
    signedInAsCashier();

    // Ne zaman: kasa ekranını açar
    renderAt('/kasa');

    // O zaman: adı, rolü ve bölüm görünür
    expect(await screen.findByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
    expect(screen.getByText('· Kasa', { exact: false })).toBeInTheDocument();
  });

  it('H14 · "Erişim yok" ekranında da kim olduğu görünür', async () => {
    // Verilen: kasiyer giriş yapmış
    signedInAsCashier();

    // Ne zaman: yetkisi olmayan yönetim ekranını açar
    renderAt('/yonetim');

    // O zaman: "Erişim yok"un yanında adı ve rolü de görünür
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
    expect(screen.getByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
  });

  it('H14 · Çıkış yapınca oturum silinir ve giriş adresine gidilir', async () => {
    // Verilen: kasiyer kasa ekranında
    signedInAsCashier();
    renderAt('/kasa');

    // Ne zaman: "Çıkış yap"a basar
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Çıkış yap' }));

    // O zaman: giriş adresine gidilir, oturum silinir
    await waitFor(() => expect(screen.getByTestId('path').textContent).toBe('/giris'));
    expect(loadSession()).toBeNull();
  });

  it.each(['/kasa', '/kasa/gecmis', '/kasa/adisyon/1'])('H14 · Yönetici %s ekranından yönetime döner', async (path) => {
    // Verilen: yönetici bir kasa ekranında
    signedInAsManager();
    renderAt(path);

    // Ne zaman: "Yönetim ekranına dön"e basar
    await userEvent.setup().click(await screen.findByRole('link', { name: 'Yönetim ekranına dön' }));

    // O zaman: yönetim ana sayfası açılır
    expect(await screen.findByRole('heading', { name: 'Yönetim' })).toBeInTheDocument();
  });

  it('H14 · Kasiyer kasa ekranında yönetim bağlantısını görmez', async () => {
    // Verilen: kasiyer giriş yapmış
    signedInAsCashier();

    // Ne zaman: kasa ekranını açar
    renderAt('/kasa');

    // O zaman: yönetime bağlantı yoktur
    await screen.findByText('Ayşe Kaya · Kasiyer');
    expect(screen.queryByRole('link', { name: 'Yönetim ekranına dön' })).not.toBeInTheDocument();
  });

  it('H14 · Yönetim ekranında yönetime dönüş bağlantısı çıkmaz', async () => {
    // Verilen: yönetici giriş yapmış
    signedInAsManager();

    // Ne zaman: yönetim ana sayfasını açar
    renderAt('/yonetim');

    // O zaman: üst çubukta yönetime dönüş bağlantısı yoktur
    await screen.findByRole('heading', { name: 'Yönetim' });
    expect(screen.queryByRole('link', { name: 'Yönetim ekranına dön' })).not.toBeInTheDocument();
  });

  it('H12 · Üst çubuktaki dil seçimiyle rol ve düğme metinleri değişir', async () => {
    // Verilen: kasiyer kasa ekranında, dil Türkçe
    signedInAsCashier();
    renderAt('/kasa');

    // Ne zaman: EN'e basar
    await userEvent.setup().click(await screen.findByRole('button', { name: 'EN' }));

    // O zaman: rol ve düğme İngilizce olur
    expect(await screen.findByText('Ayşe Kaya · Cashier')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument();
  });
});
