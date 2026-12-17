import { render, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { categories } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { setTokenProvider } from '../../shared/api/client';
import { CategoryPage } from './CategoryPage';

const endpoint = '/api/categories';

describe('Kategori listesi', () => {
  beforeEach(async () => {
    await changeLanguage('tr');
    setTokenProvider(() => 'mock-token-1');
  });

  afterEach(async () => {
    setTokenProvider(() => null);
    await changeLanguage('tr');
  });

  it('B5.4 · Yanıt beklenirken yalnızca yüklenme durumu gösterilir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json(categories)));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    expect(screen.getByRole('status')).toHaveTextContent('Kategoriler yükleniyor...');
    expect(screen.queryByText('Kategori bulunamadı.')).not.toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    await screen.findByRole('table');
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('B4-M31 · Tüm kategoriler sıra numarasına göre gösterilir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json([...categories].reverse())));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    const table = await screen.findByRole('table');
    const rows = within(table).getAllByRole('row');
    expect(rows).toHaveLength(6);
    expect(rows.slice(1).map((row) => {
      const cells = within(row).getAllByRole('cell');
      return [cells[0].textContent, cells[1].textContent];
    })).toEqual([
      ['0', 'Kampanyalı Menüler'],
      ['1', 'Çorbalar'],
      ['2', 'Ana Yemekler'],
      ['3', 'İçecekler'],
      ['4', 'Tatlılar'],
    ]);
  });

  it('B1-ÇokDilliMetin · Kategori adları kendi dil sütunlarında gösterilir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json(categories)));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    const row = await screen.findByRole('row', { name: /Çorbalar/ });
    expect(within(row).getAllByRole('cell').map((cell) => cell.textContent))
      .toEqual(['1', 'Çorbalar', 'Soups', '汤', 'Düzenle']);
  });

  it('B1-ÇokDilliMetin · Eksik ve boş çeviriler çizgiyle belirtilir', async () => {
    // Verilen
    const category = { id: 7, sortOrder: 6, name: { tr: 'Salatalar', zh: '  ' } };
    server.use(http.get(endpoint, () => HttpResponse.json([category])));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    const row = await screen.findByRole('row', { name: /Salatalar/ });
    expect(within(row).getAllByText('—')).toHaveLength(2);
  });

  it.each([
    ['tr', 'Kategori Yönetimi', ['Sıra', 'Türkçe', 'İngilizce', 'Çince', 'İşlemler']],
    ['en', 'Category Management', ['Order', 'Turkish', 'English', 'Chinese', 'Actions']],
    ['zh', '分类管理', ['排序', '土耳其语', '英语', '中文', '操作']],
  ] as const)('B1-ÇokDilliMetin · %s dilinde tablo başlıkları çevrilir', async (lang, title, headers) => {
    // Verilen
    await changeLanguage(lang);
    server.use(http.get(endpoint, () => HttpResponse.json(categories)));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    const table = await screen.findByRole('table');
    expect(table).toHaveAccessibleName(title);
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(title);
    expect(within(table).getAllByRole('columnheader').map((cell) => cell.textContent))
      .toEqual(headers);
  });

  it('B5.4 · Boş liste için tablo yerine bilgi mesajı gösterilir', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json([])));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    expect(await screen.findByText('Kategori bulunamadı.')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it.each([
    [401, 'Lütfen giriş yapın.'],
    [403, 'Bu işlem için yetkiniz yok.'],
    [500, 'Kategoriler yüklenemedi.'],
  ] as const)('B5.4 · %s yanıtında ilgili hata mesajı gösterilir', async (status, message) => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.json({}, { status })));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
    expect(screen.queryByText('Kategori bulunamadı.')).not.toBeInTheDocument();
  });

  it('B5.4 · Ağ bağlantısı kesilirse yüklenme durumu hata mesajına dönüşür', async () => {
    // Verilen
    server.use(http.get(endpoint, () => HttpResponse.error()));

    // Ne zaman
    render(<CategoryPage />);

    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent('Kategoriler yüklenemedi.');
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });
});
