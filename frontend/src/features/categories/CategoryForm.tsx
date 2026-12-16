import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { LANGUAGES } from '../../shared/i18n/setup';
import { isApiError } from '../../shared/api/problem';
import { createCategory, updateCategory, isValidCategory, type Category } from './categoryApi';
import './translations';

interface Props {
  category?: Category;
  nextOrder: number;
  onSaved: () => void;
  onCancel: () => void;
}

const labels = { tr: 'turkish', en: 'english', zh: 'chinese' } as const;

export function CategoryForm({ category, nextOrder, onSaved, onCancel }: Props) {
  const { t } = useTranslation('categories');
  const pending = useRef(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending.current) return;

    const data = new FormData(event.currentTarget);
    const read = (key: string) => String(data.get(key) ?? '').trim();
    const sort = read('sortOrder');
    const body = {
      name: { tr: read('tr'), en: read('en'), zh: read('zh') },
      sortOrder: Number(sort),
    };
    if (!sort || !isValidCategory(body)) {
      setError('invalidCategory');
      return;
    }

    pending.current = true;
    setSaving(true);
    setError('');
    try {
      if (category) await updateCategory(category.id, body);
      else await createCategory(body);
      onSaved();
    } catch (err: unknown) {
      const status = isApiError(err) ? err.status : undefined;
      if (status === 400) setError('invalidCategory');
      else if (status === 401) setError('unauthorized');
      else if (status === 403) setError('forbidden');
      else setError('saveError');
    } finally {
      pending.current = false;
      setSaving(false);
    }
  }

  return (
    <form className="category-form" noValidate onSubmit={save}>
      <h2>{t(category ? 'edit' : 'add')}</h2>
      <fieldset disabled={saving}>
        {LANGUAGES.map((lang) => (
          <label key={lang}>
            {t(labels[lang])}
            <input
              name={lang}
              defaultValue={category?.name[lang]}
              maxLength={100}
              required={lang === 'tr'}
            />
          </label>
        ))}
        <label>
          {t('sortOrder')}
          <input type="number" name="sortOrder" step={1} required
            defaultValue={category?.sortOrder ?? nextOrder} />
        </label>
        <button type="submit">{t('save')}</button>
        <button type="button" onClick={onCancel}>{t('cancel')}</button>
      </fieldset>
      {error && <p role="alert">{t(error)}</p>}
    </form>
  );
}
