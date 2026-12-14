import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError } from '../../shared/api/problem';
import {
  createCategory,
  updateCategory,
  isValidCategory,
  type Category,
} from './categoryApi';

interface Props {
  category?: Category;
  nextOrder: number;
  onSaved: () => void;
  onCancel: () => void;
}

export function CategoryForm({
  category, nextOrder, onSaved, onCancel,
}: Props) {
  const { t } = useTranslation('categories');
  const [tr, setTr] = useState(category?.name.tr ?? '');
  const [en, setEn] = useState(category?.name.en ?? '');
  const [zh, setZh] = useState(category?.name.zh ?? '');
  const [sort, setSort] = useState(
    String(category?.sortOrder ?? nextOrder)
  );
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');

  async function save() {
    setError('');

    const body = {
      name: {
        tr: tr.trim(),
        en: en.trim(),
        zh: zh.trim(),
      },
      sortOrder: Number(sort),
    };

    if (!sort.trim() || !isValidCategory(body)) {
      setError('invalidCategory');
      return;
    }

    setSaving(true);

    try {
      if (category) {
        await updateCategory(category.id, body);
      } else {
        await createCategory(body);
      }

      onSaved();
    } catch (err: unknown) {
      setError(
        isApiError(err) && err.status === 403
          ? 'forbidden'
          : isApiError(err) && err.status === 401
            ? 'unauthorized'
            : isApiError(err) && err.status === 400
              ? 'invalidCategory'
              : 'saveError'
      );
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="category-form" noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (!saving) void save();
      }}>

      <h2>{t(category ? 'edit' : 'add')}</h2>

      <fieldset disabled={saving}>
        <label>
          {t('turkish')}
          <input value={tr} maxLength={100} required
            onChange={e => setTr(e.target.value)} />
        </label>

        <label>
          {t('english')}
          <input value={en} maxLength={100}
            onChange={e => setEn(e.target.value)} />
        </label>

        <label>
          {t('chinese')}
          <input value={zh} maxLength={100}
            onChange={e => setZh(e.target.value)} />
        </label>

        <label>
          {t('sortOrder')}
          <input type="number" step={1} value={sort}
            onChange={e => setSort(e.target.value)} />
        </label>

        <button type="submit">{t('save')}</button>
        <button type="button" onClick={onCancel}>
          {t('cancel')}
        </button>
      </fieldset>

      {error && <p role="alert">{t(error)}</p>}
    </form>
  );
}