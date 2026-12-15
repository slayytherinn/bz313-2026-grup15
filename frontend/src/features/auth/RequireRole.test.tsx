import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { saveSession } from './session';

/** Testte o anki adresi okumak için. */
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

const currentPath = () => screen.getByTestId('path').textContent;
const denied = () => screen.queryByRole('heading', { name: 'Erişim yok' });

type Role = 'Manager' | 'Cashier' | 'Waiter';
const ids: Record<Role, number> = { Manager: 1, Cashier: 2, Waiter: 3 };

/** Giriş yapılmış gibi oturum saklar (sahte API bu token'ı tanır). */
function signedInAs(role: Role) {
  saveSession({
    accessToken: `mock-token-${ids[role]}`,
    expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: { id: ids[role], username: role, fullName: role, role },
  });
}

/** Oturum /api/auth/me ile doğrulanıp personel sayfası (üst çubuk) görünene kadar bekler. */
const settled = () => screen.findByRole('button', { name: 'Çıkış yap' });

describe('Korunan sayfalar (H14)', () => {
  afterEach(() => sessionStorage.clear());

  it('H14 AC3 · Kasiyer yönetim adresine girince aynı adreste "Erişim yok" görür', async () => {
    // Verilen: kasiyer giriş yapmış
    signedInAs('Cashier');

    // Ne zaman: yönetim adresini açar
    renderAt('/yonetim');

    // O zaman: adres değişmeden "Erişim yok" gösterilir
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
    expect(currentPath()).toBe('/yonetim');
  });

  it('H14 AC3 · "Kasa ekranına dön" kasiyeri kasa ekranına götürür', async () => {
    // Verilen: kasiyer "Erişim yok" ekranında
    signedInAs('Cashier');
    renderAt('/yonetim/raporlar');

    // Ne zaman: "Kasa ekranına dön"e basar
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Kasa ekranına dön' }));

    // O zaman: kasa ekranı açılır
    expect(currentPath()).toBe('/kasa');
    expect(denied()).not.toBeInTheDocument();
  });

  it('H14 · Garson kasa ekranını açabilir', async () => {
    // Verilen: garson giriş yapmış
    signedInAs('Waiter');

    // Ne zaman: kasa adresini açar
    renderAt('/kasa');

    // O zaman: "Erişim yok" çıkmaz
    await settled();
    expect(denied()).not.toBeInTheDocument();
  });

  it('H14 · Garson yönetim ekranını açamaz', async () => {
    // Verilen: garson giriş yapmış
    signedInAs('Waiter');

    // Ne zaman: yönetim adresini açar
    renderAt('/yonetim');

    // O zaman: "Erişim yok" görür
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it('H14 · Yönetici yönetim ekranını açabilir', async () => {
    // Verilen: yönetici giriş yapmış
    signedInAs('Manager');

    // Ne zaman: yönetim adresini açar
    renderAt('/yonetim');

    // O zaman: "Erişim yok" çıkmaz
    await settled();
    expect(denied()).not.toBeInTheDocument();
  });

  it('H14 · Yönetici kasa ekranını açabilir', async () => {
    // Verilen: yönetici giriş yapmış
    signedInAs('Manager');

    // Ne zaman: kasa adresini açar
    renderAt('/kasa');

    // O zaman: "Erişim yok" çıkmaz
    await settled();
    expect(denied()).not.toBeInTheDocument();
  });

  it('H14 · Giriş yapmadan korunan adres açılırsa giriş adresine gidilir', async () => {
    // Verilen: giriş yapılmamış
    // Ne zaman: kasa adresi açılır
    renderAt('/kasa');

    // O zaman: giriş adresine gidilir
    await waitFor(() => expect(currentPath()).toBe('/giris'));
  });


    it('Giriş yapmadan kategori yönetimi açılırsa giriş adresine gidilir', async () => {
    sessionStorage.clear();
    renderAt('/yonetim/kategoriler');

    await waitFor(() => expect(currentPath()).toBe('/giris'));
  });

  it('Kasiyer kategori yönetimini açamaz', async () => {
    signedInAs('Cashier');
    renderAt('/yonetim/kategoriler');

    expect(await screen.findByRole('heading', {
      name: 'Erişim yok',
    })).toBeInTheDocument();
  });

  it('Garson kategori yönetimini açamaz', async () => {
    signedInAs('Waiter');
    renderAt('/yonetim/kategoriler');

    expect(await screen.findByRole('heading', {
      name: 'Erişim yok',
    })).toBeInTheDocument();
  });

  it('Yönetici kategori yönetimini açabilir', async () => {
    signedInAs('Manager');
    renderAt('/yonetim/kategoriler');

    await settled();
    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(denied()).not.toBeInTheDocument();
    expect(currentPath()).toBe('/yonetim/kategoriler');
  });
});
