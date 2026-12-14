import { render, screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { categories } from '../../mocks/data';
import { changeLanguage } from '../../shared/i18n/setup';
import { setTokenProvider } from '../../shared/api/client';
import { CategoryPage } from './CategoryPage';

describe('Kategori listesi', () => {
  beforeEach(async () => {
    await changeLanguage('tr');
    setTokenProvider(() => 'mock-token-1');
  });

  afterEach(() => {
    setTokenProvider(() => null);
  });

  it('Kategoriler sıralı olarak gösterilir', async () => {
    server.use(
      http.get('/api/categories', () =>
        HttpResponse.json([...categories].reverse())
      )
    );

    render(<CategoryPage />);

    const table = await screen.findByRole('table');
    const rows = within(table).getAllByRole('row');

    expect(rows).toHaveLength(6);
    expect(rows[1]).toHaveTextContent('Kampanyalı Menüler');
    expect(rows[2]).toHaveTextContent('Çorbalar');
    expect(rows[2]).toHaveTextContent('Soups');
  });

  it('Boş kategori listesi gösterilir', async () => {
    server.use(
      http.get('/api/categories', () =>
        HttpResponse.json([])
      )
    );

    render(<CategoryPage />);

    expect(await screen.findByText('Kategori bulunamadı.'))
      .toBeInTheDocument();
  });

  it.each([
    [401, 'Lütfen giriş yapın.'],
    [403, 'Bu işlem için yetkiniz yok.'],
    [500, 'Kategoriler yüklenemedi.'],
  ] as const)('%s hata mesajı gösterilir', async (status, message) => {
    server.use(
      http.get('/api/categories', () =>
        HttpResponse.json({}, { status })
      )
    );

    render(<CategoryPage />);

    expect(await screen.findByRole('alert'))
      .toHaveTextContent(message);

    expect(screen.queryByRole('table'))
      .not.toBeInTheDocument();
  });
});