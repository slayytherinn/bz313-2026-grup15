import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { setOnMenu, type AdminProduct } from './productApi';

export function actionError(error: unknown) {
  if (error instanceof NetworkError) return 'network';
  if (isApiError(error)) {
    if (error.status === 401) return 'unauthorized';
    if (error.status === 403) return 'editForbidden';
    if (error.status === 404) return 'notFound';
    if (error.status === 400) return 'invalid';
    if (error.status === 409) return 'conflict';
  }
  return 'saveError';
}

interface Props {
  product: Pick<AdminProduct, 'id' | 'isOnMenu'>;
  name: string;
  disabled: boolean;
  refresh: () => void;
}

export function ProductActions({ product, name, disabled, refresh }: Props) {
  const { t } = useTranslation('products');
  const busy = useRef(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState('');
  async function run(action: () => Promise<unknown>) {
    if (busy.current) return;
    busy.current = true;
    setPending(true);
    setError('');
    try {
      await action();
      refresh();
    } catch (err) {
      setError(actionError(err));
      busy.current = false;
      setPending(false);
    }
  }
  const menu = t(product.isOnMenu ? 'hide' : 'show');
  return (
    <>
      <button type="button" disabled={disabled || pending} aria-label={menu + ' · ' + name}
        onClick={() => run(() => setOnMenu(product.id, !product.isOnMenu))}>{menu}</button>
      {error && <span role="alert">{t(error)}</span>}
    </>
  );
}
