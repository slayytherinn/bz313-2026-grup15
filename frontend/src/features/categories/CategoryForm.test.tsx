import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import { CategoryForm } from './CategoryForm';
import './translations';

describe('Kategori ekleme ve düzenleme', () => {
  beforeEach(() => changeLanguage('tr'));

  it('Yeni kategori kaydedilir', async () => {
    const onSaved = vi.fn();

    server.use(http.post('/api/categories', async ({ request }) => {
      expect(await request.json()).toEqual({
        name: { tr: 'Salatalar', en: '', zh: '' },
        sortOrder: 5,
      });
      return HttpResponse.json({}, { status: 201 });
    }));

    render(<CategoryForm nextOrder={5}
      onSaved={onSaved} onCancel={vi.fn()} />);

    fireEvent.change(screen.getByLabelText('Türkçe'), {
      target: { value: 'Salatalar' },
    });
    fireEvent.click(screen.getByText('Kaydet'));

    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
  });

  it('Mevcut kategori düzenlenir', async () => {
    const onSaved = vi.fn();

    server.use(http.put('/api/categories/1', async ({ request }) => {
      expect(await request.json()).toMatchObject({
        name: { tr: 'Sıcak Çorbalar' },
      });
      return HttpResponse.json({});
    }));

    render(<CategoryForm
      category={{ id: 1, name: { tr: 'Çorbalar' }, sortOrder: 1 }}
      nextOrder={5} onSaved={onSaved} onCancel={vi.fn()} />);

    fireEvent.change(screen.getByLabelText('Türkçe'), {
      target: { value: 'Sıcak Çorbalar' },
    });
    fireEvent.click(screen.getByText('Kaydet'));

    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
  });

  it('Boş kategori adı reddedilir', async () => {
    const onSaved = vi.fn();

    render(<CategoryForm nextOrder={5}
      onSaved={onSaved} onCancel={vi.fn()} />);

    fireEvent.click(screen.getByText('Kaydet'));

    expect(await screen.findByRole('alert'))
      .toHaveTextContent('Kategori bilgilerini kontrol edin.');
    expect(onSaved).not.toHaveBeenCalled();
  });

  it('Yetkisiz kayıt reddedilir', async () => {
    server.use(http.post('/api/categories', () =>
      HttpResponse.json({}, { status: 403 })
    ));

    render(<CategoryForm nextOrder={5}
      onSaved={vi.fn()} onCancel={vi.fn()} />);

    fireEvent.change(screen.getByLabelText('Türkçe'), {
      target: { value: 'Salatalar' },
    });
    fireEvent.click(screen.getByText('Kaydet'));

    expect(await screen.findByRole('alert'))
      .toHaveTextContent('Bu işlem için yetkiniz yok.');
  });
});