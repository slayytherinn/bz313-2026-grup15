import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError } from '../../shared/api/problem';
import { getCategories, type Category } from './categoryApi';
import { CategoryForm } from './CategoryForm';
import './CategoryPage.css';
import './translations';

export function CategoryPage() {
  const { t } = useTranslation('categories');
  const titleId = useId();
  const [categories, setCategories] = useState<Category[] | null>(null);
  const [error, setError] = useState('');

  const [editing, setEditing] = useState<Category | 'new' | null>(null);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    const controller = new AbortController();

    getCategories(controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) setCategories(result);
      })
      .catch((err: unknown) => {
        if (controller.signal.aborted) return;

        setError(
          isApiError(err) && err.status === 403
            ? 'forbidden'
            : isApiError(err) && err.status === 401
              ? 'unauthorized'
              : 'connectionError'
        );
      });

    return () => controller.abort();
  }, [reload]);

  return (
    <section className="category-page">
      <h1 id={titleId}>{t('title')}</h1>

      {categories && editing === null && (
        <button type="button" onClick={() => setEditing('new')}>
          {t('add')}
        </button>
      )}

      {categories && editing !== null && (
        <CategoryForm
          key={editing === 'new' ? 'new' : editing.id}
          category={editing === 'new' ? undefined : editing}
          nextOrder={Math.min(2_147_483_647, (categories.at(-1)?.sortOrder ?? 0) + 1)}
          onCancel={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            setCategories(null);
            setError('');
            setReload((prev) => prev + 1);
          }}
        />
      )}

      {!categories && !error && <p role="status">{t('loading')}</p>}
      {error && <p role="alert">{t(error)}</p>}

      {categories && (
        categories.length === 0 ? (
          <p>{t('empty')}</p>
        ) : (
          <div className="category-table-wrapper">
            <table className="category-table" aria-labelledby={titleId}>
              <thead>
                <tr>
                  <th scope="col">{t('sortOrder')}</th>
                  <th scope="col">{t('turkish')}</th>
                  <th scope="col">{t('english')}</th>
                  <th scope="col">{t('chinese')}</th>
                  <th scope="col">{t('actions')}</th>
                </tr>
              </thead>
              <tbody>
                {categories.map((category) => (
                  <tr key={category.id}>
                    <td>{category.sortOrder}</td>
                    <td>{category.name.tr}</td>
                    <td>{category.name.en?.trim() || '—'}</td>
                    <td>{category.name.zh?.trim() || '—'}</td>
                    <td>
                      <button
                        type="button"
                        disabled={editing !== null}
                        onClick={() => setEditing(category)}
                      >
                        {t('edit')}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )
      )}
    </section>
  );
}
