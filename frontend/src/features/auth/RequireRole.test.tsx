import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { resetCategories } from '../../mocks/handlers/categories';
import { changeLanguage } from '../../shared/i18n/setup';
import type { StaffRole } from '../../shared/contract';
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

const ids: Record<StaffRole, number> = { Manager: 1, Cashier: 2, Waiter: 3, Printer: 4 };

/** Giriş yapılmış gibi oturum saklar (sahte API bu token'ı tanır). */
function signedInAs(role: StaffRole) {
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
});

describe('Kategori yönetimi rotası', () => {
  const path = '/yonetim/kategoriler';

  afterEach(async () => {
    sessionStorage.clear();
    resetCategories();
    await changeLanguage('tr');
  });

  it('B6 · Oturumsuz kullanıcı giriş ekranına yönlendirilir', async () => {
    // Verilen
    sessionStorage.clear();
    // Ne zaman
    renderAt(path);
    // O zaman
    await waitFor(() => expect(currentPath()).toBe('/giris'));
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it.each(['Cashier', 'Waiter', 'Printer'] as const)('B6 · %s kategori yönetimini açamaz', async (role) => {
    // Verilen
    signedInAs(role);
    // Ne zaman
    renderAt(path);
    // O zaman
    expect(await screen.findByRole('heading', { name: 'Erişim yok' })).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    expect(currentPath()).toBe(path);
  });

  it.each([
    ['tr', 'Kategori Yönetimi'], ['en', 'Category Management'], ['zh', '分类管理'],
  ] as const)('B5.4 · Manager %s dilinde kategori listesini açabilir', async (lang, title) => {
    // Verilen
    await changeLanguage(lang);
    signedInAs('Manager');
    // Ne zaman
    renderAt(path);
    // O zaman
    expect(await screen.findByRole('table', { name: title })).toBeInTheDocument();
    expect(screen.getByRole('cell', { name: 'Çorbalar' })).toBeInTheDocument();
    expect(denied()).not.toBeInTheDocument();
    expect(currentPath()).toBe(path);
  });

  it.each(['Yeni kategori', 'Düzenle'])('B5.4 · %s kaydı yenilenen listede görünür', async (action) => {
    // Verilen
    signedInAs('Manager');
    renderAt(path);
    const user = userEvent.setup();
    await user.click((await screen.findAllByRole('button', { name: action }))[0]);
    // Ne zaman
    const field = screen.getByLabelText('Türkçe');
    await user.clear(field);
    await user.type(field, 'Salatalar');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));
    // O zaman
    expect(await screen.findByRole('cell', { name: 'Salatalar' })).toBeInTheDocument();
    expect(screen.getAllByRole('row')).toHaveLength(action === 'Yeni kategori' ? 7 : 6);
  });
});
