import { act, render, renderHook, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { MOCK_PASSWORD } from '../../mocks/data';
import { AuthProvider, ScreenAccessError, useAuth } from './AuthProvider';
import { loadSession, saveSession } from './session';

/** Testte o anki adresi okumak için. */
function CurrentPath() {
  return <output data-testid="path">{useLocation().pathname}</output>;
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

type Role = 'Manager' | 'Cashier' | 'Waiter';
const accounts: Record<Role, { id: number; username: string; fullName: string }> = {
  Manager: { id: 1, username: 'yonetici', fullName: 'Yönetici' },
  Cashier: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya' },
  Waiter: { id: 3, username: 'garson1', fullName: 'Garson' },
};

/** Giriş yapılmış gibi oturum saklar (sahte API bu token'ı tanır). */
function signedInAs(role: Role, expiresInMs = 60 * 60 * 1000) {
  const account = accounts[role];
  saveSession({
    accessToken: `mock-token-${account.id}`,
    expiresAt: new Date(Date.now() + expiresInMs).toISOString(),
    user: { ...account, role },
  });
}

describe('Personel oturumu ve korunan sayfalar (H14)', () => {
  afterEach(() => sessionStorage.clear());

  it('H14 AC3 · Kasiyer yönetim adresine girince aynı adreste "Erişim yok" görür', async () => {
    // Verilen: kasiyer giriş yapmış
    signedInAs('Cashier');

    // Ne zaman: yönetim adresini açar
    renderAt('/yonetim');

    // O zaman: adres değişmeden "Erişim yok" gösterilir
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
    expect(currentPath()).toBe('/yonetim');
    expect(screen.getByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
  });

  it('H14 AC3 · "Kasa ekranına dön" kasiyeri kasa ekranına götürür', async () => {
    signedInAs('Cashier');
    renderAt('/yonetim/raporlar');
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Kasa ekranına dön' }));
    expect(currentPath()).toBe('/kasa');
    expect(screen.queryByRole('heading', { name: 'Erişim yok' })).not.toBeInTheDocument();
  });

  it('H14 · Garson kasa ekranını açabilir, yönetim ekranını açamaz', async () => {
    signedInAs('Waiter');
    const { unmount } = renderAt('/kasa');
    expect(await screen.findByText('Garson · Garson')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Erişim yok' })).not.toBeInTheDocument();
    unmount();

    renderAt('/yonetim');
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
  });

  it('H14 · Yönetici hem yönetim hem kasa ekranını açabilir', async () => {
    signedInAs('Manager');
    const { unmount } = renderAt('/yonetim');
    expect(await screen.findByText('Yönetici · Yönetici')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Erişim yok' })).not.toBeInTheDocument();
    unmount();

    renderAt('/kasa');
    expect(await screen.findByText('Yönetici · Yönetici')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Erişim yok' })).not.toBeInTheDocument();
  });

  it('H14 · Giriş yapmadan korunan adres açılırsa giriş adresine gidilir', async () => {
    renderAt('/kasa');
    await waitFor(() => expect(currentPath()).toBe('/giris'));
  });

  it('H14 · Çıkış yapınca oturum silinir ve giriş adresine gidilir', async () => {
    signedInAs('Cashier');
    renderAt('/kasa');
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Çıkış yap' }));
    await waitFor(() => expect(currentPath()).toBe('/giris'));
    expect(loadSession()).toBeNull();
  });

  it('H14 · Sunucu saklı token\'ı tanımazsa (401) oturum kapanır', async () => {
    // Verilen: sunucunun tanımadığı bir token saklı
    saveSession({
      accessToken: 'gecersiz-token',
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      user: { id: 2, username: 'kasa1', fullName: 'Ayşe Kaya', role: 'Cashier' },
    });

    // Ne zaman: sayfa açılır (oturum GET /api/auth/me ile doğrulanır)
    renderAt('/kasa');

    // O zaman: oturum silinir, giriş adresine gidilir
    await waitFor(() => expect(currentPath()).toBe('/giris'));
    expect(loadSession()).toBeNull();
  });

  it('H14 · Süresi geçmiş saklı oturum kullanılmaz', async () => {
    signedInAs('Cashier', -1000);
    renderAt('/kasa');
    await waitFor(() => expect(currentPath()).toBe('/giris'));
  });
});

describe('Oturum açma (AuthProvider.login)', () => {
  const wrapper = ({ children }: { children: ReactNode }) => <AuthProvider>{children}</AuthProvider>;

  afterEach(() => sessionStorage.clear());

  it('H14 · Doğru bilgilerle giriş yapılınca oturum saklanır', async () => {
    const { result } = renderHook(() => useAuth(), { wrapper });
    await act(() => result.current.login('kasa1', MOCK_PASSWORD));
    expect(result.current.status).toBe('signedIn');
    expect(result.current.user?.role).toBe('Cashier');
    expect(loadSession()?.accessToken).toBe('mock-token-2');
  });

  it('H14 · Fiş programı hesabıyla giriş reddedilir, oturum saklanmaz', async () => {
    const { result } = renderHook(() => useAuth(), { wrapper });
    await expect(result.current.login('yazici', MOCK_PASSWORD)).rejects.toBeInstanceOf(ScreenAccessError);
    expect(result.current.status).toBe('signedOut');
    expect(loadSession()).toBeNull();
  });
});
