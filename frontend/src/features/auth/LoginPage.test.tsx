import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { MOCK_PASSWORD } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

async function signIn(username: string, password: string) {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText('Kullanıcı adı'), username);
  await user.type(screen.getByLabelText('Parola'), password);
  await user.click(screen.getByRole('button', { name: 'Giriş yap' }));
  return user;
}

describe('Personel girişi (H14)', () => {
  afterEach(async () => {
    sessionStorage.clear();
    await changeLanguage('tr');
  });

  it('H14 AC1 · Kasiyer doğru bilgilerle girince kasa ekranı açılır', async () => {
    // Verilen: giriş ekranı
    renderAt('/giris');

    // Ne zaman: kasiyer doğru kullanıcı adı ve parolayı girer
    await signIn('kasa1', MOCK_PASSWORD);

    // O zaman: kasa ekranı, adı ve rolüyle açılır
    expect(await screen.findByText('Ayşe Kaya · Kasiyer')).toBeInTheDocument();
    expect(screen.getByText('· Kasa', { exact: false })).toBeInTheDocument();
  });

  it('H14 AC1 · Yönetici doğru bilgilerle girince yönetim ekranı açılır', async () => {
    renderAt('/giris');
    await signIn('yonetici', MOCK_PASSWORD);
    expect(await screen.findByText('Yönetici · Yönetici')).toBeInTheDocument();
    expect(screen.getByText('· Yönetim', { exact: false })).toBeInTheDocument();
  });

  it('H14 AC2 · Yanlış parolada "Kullanıcı adı veya parola hatalı" görünür ve parola silinmez', async () => {
    // Verilen: giriş ekranı
    renderAt('/giris');

    // Ne zaman: yanlış parola girilir
    await signIn('kasa1', 'yanlis-parola');

    // O zaman: hata mesajı görünür, kullanıcı giriş ekranında kalır
    expect(await screen.findByRole('alert')).toHaveTextContent('Kullanıcı adı veya parola hatalı');
    expect(screen.getByLabelText('Parola')).toHaveValue('yanlis-parola');
    expect(screen.getByLabelText('Parola')).toHaveAttribute('aria-invalid', 'true');
  });
});
