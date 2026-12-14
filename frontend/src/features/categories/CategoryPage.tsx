import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError } from '../../shared/api/problem';
import { getCategories, type Category } from './categoryApi';
import { CategoryForm } from './CategoryForm';
import './CategoryPage.css';
import './translations';

export function CategoryPage() {
  const { t } = useTranslation('categories');
  const [categories, setCategories] = useState<Category[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [editing, setEditing] =
    useState<Category | 'new' | null>(null);

  const [reload, setReload] = useState(0);

  useEffect(() => {
    const controller = new AbortController();

    getCategories(controller.signal)
      .then((result) => {
        if (!controller.signal.aborted) {
          setCategories(
            [...result].sort((a, b) => a.sortOrder - b.sortOrder)
          );
        }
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
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });

    return () => controller.abort();
  }, [reload]);

  return (
    <section className="category-page">
      <h1>{t('title')}</h1>

      {!loading && !error && editing === null && (
        <button type="button" onClick={() => setEditing('new')}>
          {t('add')}
        </button>
      )}

      {editing !== null && (
        <CategoryForm
          key={editing === 'new' ? 'new' : editing.id}
          category={editing === 'new' ? undefined : editing}
          nextOrder={Math.max(0, ...categories.map(c => c.sortOrder)) + 1}
          onCancel={() => setEditing(null)}
          onSaved={() => {
            setEditing(null);
            setLoading(true);
            setError('');
            setReload(prev => prev + 1);
          }}
        />
      )}

      {loading && <p role="status">{t('loading')}</p>}
      {error && <p role="alert">{t(error)}</p>}

      {!loading && !error && (
        categories.length === 0 ? (
          <p>{t('empty')}</p>
        ) : (
          <div className="category-table-wrapper">
            <table className="category-table">
              <thead>
                <tr>
                  <th>{t('sortOrder')}</th>
                  <th>{t('turkish')}</th>
                  <th>{t('english')}</th>
                  <th>{t('chinese')}</th>
                  <th>{t('actions')}</th>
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