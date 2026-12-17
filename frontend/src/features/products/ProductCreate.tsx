import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { LANGUAGES } from '../../shared/i18n/setup';
import { createProduct } from './productApi';

interface Props {
  categories: number[];
  category?: number;
  onCancel: () => void;
  onSaved: () => void;
}

function errorKey(error: unknown) {
  if (error instanceof RangeError && error.message === 'price') return 'invalidPrice';
  if (error instanceof RangeError && error.message === 'name') return 'invalidName';
  if (error instanceof NetworkError) return 'network';
  if (isApiError(error)) {
    if (error.status === 401) return 'unauthorized';
    if (error.status === 403) return 'forbidden';
    if (error.status === 400) return 'invalid';
  }
  return 'saveError';
}

export function ProductCreate({ categories, category, onCancel, onSaved }: Props) {
  const { t } = useTranslation('products');
  const pending = useRef(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending.current) return;
    const data = new FormData(event.currentTarget);
    const read = (key: string) => String(data.get(key) ?? '').trim();
    const localized = (key: string) => ({
      tr: read(key + 'tr'), en: read(key + 'en'), zh: read(key + 'zh'),
    });
    const categoryId = categories.find(id => String(id) === read('category'));
    if (categoryId === undefined) return setError('choose');
    const raw = read('price');
    const price = /^\d+([.,]\d{1,2})?$/.test(raw) ? Number(raw.replace(',', '.')) : NaN;
    pending.current = true;
    setSaving(true);
    setError('');
    try {
      // createProduct ortak validateProduct ile doğrular. Yanıt gövdesine bağımlılık yok.
      await createProduct({ categoryId, price, name: localized('name'), description: localized('description') });
    } catch (err) {
      setError(errorKey(err));
      pending.current = false;
      setSaving(false);
      return;
    }
    onSaved();
  }

  return (
    <form className="product-create" onSubmit={submit} aria-label={t('add')} noValidate>
      <fieldset disabled={saving}>
        <legend>{t('add')}</legend>
        <div className="product-fields">
          {LANGUAGES.map(lang => (
            <div key={lang}>
              <label>{t('name')} ({lang.toUpperCase()})
                <input name={'name' + lang} lang={lang} required={lang === 'tr'} maxLength={100} />
              </label>
              <label>{t('description')} ({lang.toUpperCase()})
                <textarea name={'description' + lang} lang={lang} maxLength={500} />
              </label>
            </div>
          ))}
        </div>
        <div className="product-fields">
          <label>{t('categoryLabel')}
            <select required name="category" defaultValue={category ?? ''}>
              <option value="">{t('choose')}</option>
              {categories.map(id => <option key={id} value={id}>{t('category', { id })}</option>)}
            </select>
          </label>
          <label>{t('price')}<input required inputMode="decimal" name="price" /></label>
        </div>
        {error && <p role="alert">{t(error)}</p>}
        <button type="submit" className="product-add">{t(saving ? 'saving' : 'save')}</button>
        <button type="button" onClick={onCancel}>{t('cancel')}</button>
      </fieldset>
    </form>
  );
}
