import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError } from '../../shared/api/problem';
import { getCategories, type Category } from './categoryApi';
import './CategoryPage.css';
import './translations';

export function CategoryPage() {
  const { t } = useTranslation('categories');
  const titleId = useId();
  const [categories, setCategories] = useState<Category[] | null>(null);
  const [error, setError] = useState('');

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
  }, []);

  return (
    <section className="category-page">
      <h1 id={titleId}>{t('title')}</h1>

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
                </tr>
              </thead>
              <tbody>
                {categories.map((category) => (
                  <tr key={category.id}>
                    <td>{category.sortOrder}</td>
                    <td>{category.name.tr}</td>
                    <td>{category.name.en?.trim() || '—'}</td>
                    <td>{category.name.zh?.trim() || '—'}</td>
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
