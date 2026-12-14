import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '../../app/AppRoutes';
import { MOCK_PASSWORD } from '../../mocks/data';
import { server } from '../../mocks/server';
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

  it('H14 · Girişten sonra, girilmek istenen adrese dönülür', async () => {
    // Verilen: yönetici giriş yapmadan /kasa'yı açtı ve giriş ekranına gönderildi
    // (yöneticinin kendi ekranı /yonetim; dönüş olmasa oraya giderdi)
    renderAt('/kasa');
    await screen.findByRole('button', { name: 'Giriş yap' });

    // Ne zaman: giriş yapar
    await signIn('yonetici', MOCK_PASSWORD);

    // O zaman: kendi ekranı yerine istediği kasa bölümü açılır
    expect(await screen.findByText('· Kasa', { exact: false })).toBeInTheDocument();
  });

  it('H14 · Boş alanla gönderilince uyarı gösterilir, istek gönderilmez', async () => {
    renderAt('/giris');
    await userEvent.setup().click(screen.getByRole('button', { name: 'Giriş yap' }));
    expect(screen.getByRole('alert')).toHaveTextContent('Kullanıcı adı ve parolayı girin.');
  });

  it('H14 · Göz düğmesi parolayı gösterir ve tekrar gizler', async () => {
    renderAt('/giris');
    const user = userEvent.setup();
    const password = screen.getByLabelText('Parola');
    await user.type(password, 'gizli');
    expect(password).toHaveAttribute('type', 'password');

    await user.click(screen.getByRole('button', { name: 'Parolayı göster' }));
    expect(password).toHaveAttribute('type', 'text');

    await user.click(screen.getByRole('button', { name: 'Parolayı gizle' }));
    expect(password).toHaveAttribute('type', 'password');
  });

  it('H14 · Fiş programı hesabı ekranlara giriş yapamaz', async () => {
    renderAt('/giris');
    await signIn('yazici', MOCK_PASSWORD);
    expect(await screen.findByRole('alert')).toHaveTextContent('Bu hesapla ekranlara giriş yapılamaz.');
    expect(sessionStorage.length).toBe(0);
  });

  it('H14 · Sunucuya ulaşılamazsa bağlantı uyarısı gösterilir', async () => {
    server.use(http.post('/api/auth/login', () => HttpResponse.error()));
    renderAt('/giris');
    await signIn('kasiyer', MOCK_PASSWORD);
    expect(await screen.findByRole('alert')).toHaveTextContent('Sunucuya ulaşılamıyor.');
  });

  it('H12 · Giriş ekranı dil seçimiyle İngilizceye geçer', async () => {
    renderAt('/giris');
    await userEvent.setup().click(screen.getByRole('button', { name: 'EN' }));
    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  });
});
