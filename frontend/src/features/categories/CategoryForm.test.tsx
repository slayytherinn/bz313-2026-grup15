import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { server } from '../../mocks/server';
import { changeLanguage } from '../../shared/i18n/setup';
import type { CategoryInput } from './categoryApi';
import { CategoryForm } from './CategoryForm';
import { CategoryPage } from './CategoryPage';

const url = '/api/categories';
const soup = { id: 1, name: { tr: 'Çorbalar', en: 'Soups', zh: '汤' }, sortOrder: 1 };
const change = (label: string, value: string) =>
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByText('Kaydet'));

function openForm(edit = false) {
  const onSaved = vi.fn();
  render(<CategoryForm category={edit ? soup : undefined} nextOrder={5}
    onSaved={onSaved} onCancel={vi.fn()} />);
  return onSaved;
}

describe('Kategori ekleme ve düzenleme', () => {
  beforeEach(() => changeLanguage('tr'));
  afterEach(() => { vi.restoreAllMocks(); });

  it('B5.4 · Yeni kategori POST ile kaydedilir ve liste yenilenir', async () => {
    // Verilen
    let body: CategoryInput | undefined;
    server.use(
      http.get(url, () => HttpResponse.json(body ? [{ id: 6, ...body }] : [])),
      http.post(url, async ({ request }) => {
        body = await request.json() as CategoryInput;
        return HttpResponse.json({ id: 6, ...body }, { status: 201 });
      })
    );
    render(<CategoryPage />);
    fireEvent.click(await screen.findByText('Yeni kategori'));
    // Ne zaman
    change('Türkçe', ' Salatalar ');
    change('Sıra', '5');
    save();
    // O zaman
    expect(await screen.findByRole('cell', { name: 'Salatalar' })).toBeInTheDocument();
    expect(body).toEqual({ name: { tr: 'Salatalar', en: '', zh: '' }, sortOrder: 5 });
    expect(screen.queryByText('Kaydet')).not.toBeInTheDocument();
  });

  it('B5.4 · PUT seçilen kategorinin adını ve sırasını günceller', async () => {
    // Verilen
    let body: unknown;
    server.use(http.put(url + '/1', async ({ request }) => {
      body = await request.json();
      return new HttpResponse(null, { status: 204 });
    }));
    const onSaved = openForm(true);
    // Ne zaman
    change('Türkçe', 'Sıcak Çorbalar');
    change('Sıra', '0');
    save();
    // O zaman
    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
    expect(body).toEqual({ name: { ...soup.name, tr: 'Sıcak Çorbalar' }, sortOrder: 0 });
  });

  it('B5.4 · İptal değişiklikleri kaydetmeden formu kapatır', async () => {
    // Verilen
    server.use(http.get(url, () => HttpResponse.json([soup])));
    render(<CategoryPage />);
    fireEvent.click(await screen.findByText('Düzenle'));
    const request = vi.spyOn(globalThis, 'fetch');
    change('Türkçe', 'Yeni');
    // Ne zaman
    fireEvent.click(screen.getByText('İptal'));
    // O zaman
    expect(request).not.toHaveBeenCalled();
    expect(screen.queryByText('Kaydet')).not.toBeInTheDocument();
    expect(screen.getByText('Çorbalar')).toBeInTheDocument();
    expect(screen.getByText('Düzenle')).toBeEnabled();
  });

  it('B3-Category · Önerilen sıra Int32 sınırını aşmaz', async () => {
    // Verilen
    server.use(http.get(url, () => HttpResponse.json([{ ...soup, sortOrder: 2147483647 }])));
    render(<CategoryPage />);
    // Ne zaman
    fireEvent.click(await screen.findByText('Yeni kategori'));
    // O zaman
    expect(screen.getByLabelText('Sıra')).toHaveValue(2147483647);
  });

  it.each([
    ['Türkçe', ''], ['Türkçe', '   '],
    ['Türkçe', 'a'.repeat(101)], ['İngilizce', 'a'.repeat(101)], ['Çince', '汤'.repeat(101)],
    ['Sıra', ''], ['Sıra', '1.5'], ['Sıra', '-2147483649'], ['Sıra', '2147483648'],
  ])('B1.3 / B3-Category · Geçersiz %s alanı gönderilmez (%#)', (field, value) => {
    // Verilen
    const request = vi.spyOn(globalThis, 'fetch');
    const onSaved = openForm();
    change('Türkçe', 'Salatalar');
    // Ne zaman
    change(field, value);
    save();
    // O zaman
    expect(screen.getByRole('alert')).toHaveTextContent('Kategori bilgilerini kontrol edin.');
    expect(request).not.toHaveBeenCalled();
    expect(onSaved).not.toHaveBeenCalled();
  });

  it.each(['-2147483648', '2147483647'])('B1.3 / B3-Category · 100 karakter ve %s geçerlidir', async (order) => {
    // Verilen
    let body: unknown;
    server.use(http.post(url, async ({ request }) => {
      body = await request.json();
      return new HttpResponse(null, { status: 201 });
    }));
    const onSaved = openForm();
    const name = { tr: 'ş'.repeat(100), en: 'a'.repeat(100), zh: '汤'.repeat(100) };
    // Ne zaman
    change('Türkçe', name.tr);
    change('İngilizce', name.en);
    change('Çince', name.zh);
    change('Sıra', order);
    save();
    // O zaman
    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
    expect(body).toEqual({ name, sortOrder: Number(order) });
  });

  it('B5.4 · Kayıt sırasında form kilitlenir ve yalnız bir istek gider', async () => {
    // Verilen
    let count = 0;
    server.use(http.post(url, () => {
      count++;
      return new HttpResponse(null, { status: 201 });
    }));
    const onSaved = openForm();
    change('Türkçe', 'Salatalar');
    const form = screen.getByText('Kaydet').closest('form')!;
    // Ne zaman
    act(() => {
      fireEvent.submit(form);
      fireEvent.submit(form);
    });
    // O zaman
    expect(screen.getByText('Kaydet')).toBeDisabled();
    expect(screen.getByText('İptal')).toBeDisabled();
    await waitFor(() => expect(onSaved).toHaveBeenCalledOnce());
    expect(count).toBe(1);
  });

  it.each([
    [400, 'Kategori bilgilerini kontrol edin.'],
    [401, 'Lütfen giriş yapın.'],
    [403, 'Bu işlem için yetkiniz yok.'],
    [404, 'Kategori kaydedilemedi.'],
    [500, 'Kategori kaydedilemedi.'],
  ] as const)('B5.4 · %s hatasında form bilgileri korunur', async (status, message) => {
    // Verilen
    const handler = () => HttpResponse.json({}, { status });
    server.use(status === 404 ? http.put(url + '/1', handler) : http.post(url, handler));
    const onSaved = openForm(status === 404);
    // Ne zaman
    change('Türkçe', 'Salatalar');
    save();
    // O zaman
    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(screen.getByLabelText('Türkçe')).toHaveValue('Salatalar');
    expect(screen.getByText('Kaydet')).toBeEnabled();
    expect(onSaved).not.toHaveBeenCalled();
  });
});
