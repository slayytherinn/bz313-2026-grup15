import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { isApiError, NetworkError } from '../../shared/api/problem';
import { LANGUAGES } from '../../shared/i18n/setup';
import { pickLocalized } from '../../shared/i18n/localized';
import type { Category } from '../categories/categoryApi';
import { createProduct, updateProduct } from './productApi';
import { BundleFields, readBundle } from './BundleFields';
import type { EditableProduct } from './parseProductList';

interface Props {
  products: EditableProduct[];
  product?: EditableProduct;
  categories: Category[];
  category?: number;
  onCancel: () => void;
  onSaved: () => void;
}

function errorKey(error: unknown, editing: boolean) {
  if (error instanceof RangeError && error.message === 'price') return 'invalidPrice';
  if (error instanceof RangeError && error.message === 'name') return 'invalidName';
  if (error instanceof NetworkError) return 'network';
  if (isApiError(error)) {
    if (error.status === 401) return 'unauthorized';
    if (error.status === 403) return editing ? 'editForbidden' : 'forbidden';
    if (error.status === 404 && editing) return 'notFound';
    if (error.status === 400) return 'invalid';
  }
  return 'saveError';
}

export function ProductForm({ product, products, categories, category, onCancel, onSaved }: Props) {
  const { t, i18n } = useTranslation('products');
  const campaign = categories.find(c => c.name.tr.trim() === 'Kampanyalı Menüler');
  const title = t(product ? 'edit' : 'add');
  const pending = useRef(false);
  const [saving, setSaving] = useState(false);
  const [bundle, setBundle] = useState(!!product?.bundleItems);
  const [error, setError] = useState('');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending.current) return;
    const data = new FormData(event.currentTarget);
    const bundleItems = bundle ? readBundle(data, products) : undefined;
    if (bundle && !bundleItems) return setError('bundleRule');
    const read = (key: string) => String(data.get(key) ?? '').trim();
    const localized = (key: 'name' | 'description') => {
      const previous = product?.[key];
      const values = { tr: read(key + 'tr'), en: read(key + 'en'), zh: read(key + 'zh') };
      return previous && LANGUAGES.every(lang => values[lang] === (previous[lang] ?? '')) ? previous : values;
    };
    const categoryId = bundle ? campaign?.id : categories.find(c => String(c.id) === read('category'))?.id;
    if (bundle && !campaign) return setError('missingCampaign');
    if (categoryId === undefined) return setError('choose');
    const raw = read('price');
    const price = /^-?\d+([.,]\d{1,2})?$/.test(raw) ? Number(raw.replace(',', '.')) : NaN;
    pending.current = true;
    setSaving(true);
    setError('');
    try {
      const description = localized('description');
      const allergenText = read('allergens');
      const input = {
        isBundle: bundle, bundleItems, isFeatured: data.has('featured'),
        allergens: product?.allergens && allergenText === product.allergens.join(', ')
          ? product.allergens : allergenText.split(/[,，\n]/).map(value => value.trim()).filter(Boolean),
        categoryId, price, name: localized('name'),
        description: product && !product.description && !Object.values(description).some(Boolean)
          ? undefined : description,
      };
      // PUT tüm yazılabilir alanları değiştirir. Formda olmayanları seçilen üründen koru.
      if (product) await updateProduct(product.id, { ...product, ...input });
      else await createProduct(input);
    } catch (err) {
      const key = errorKey(err, !!product);
      setError(key === 'invalidPrice' && (!raw || price <= 0) ? 'positivePrice' : key);
      pending.current = false;
      setSaving(false);
      return;
    }
    onSaved();
  }

  return (
    <form className="product-create" onSubmit={submit} aria-label={title} noValidate>
      <fieldset disabled={saving}>
        <legend>{title}</legend>
        <div className="product-fields">
          {LANGUAGES.map(lang => (
            <div key={lang}>
              <label>{t('name')} ({lang.toUpperCase()})
                <input name={'name' + lang} lang={lang} required={lang === 'tr'} maxLength={100}
                  defaultValue={product?.name[lang]} autoFocus={lang === 'tr'} />
              </label>
              <label>{t('description')} ({lang.toUpperCase()})
                <textarea name={'description' + lang} lang={lang} maxLength={500} defaultValue={product?.description?.[lang]} />
              </label>
            </div>
          ))}
        </div>
        <div className="product-fields">
          <label>{t('categoryLabel')}
            <select required name="category" key={String(bundle)} disabled={bundle}
              defaultValue={bundle ? campaign?.id ?? '' : product?.categoryId ?? category ?? ''}>
              <option value="">{t('choose')}</option>
              {categories.map(c => <option key={c.id} value={c.id}>{pickLocalized(c.name, i18n.language)}</option>)}
            </select>
          </label>
          <label>{t('price')}<input required inputMode="decimal" name="price" defaultValue={product?.price} /></label>
          <label>{t('allergens')}<input name="allergens" defaultValue={product?.allergens?.join(', ')} /></label>
        </div>
        <label><input type="checkbox" name="featured" defaultChecked={product?.isFeatured} />{t('featured')}</label>
        {!product && <label><input type="checkbox" checked={bundle}
          onChange={event => setBundle(event.target.checked)} />{t('bundle')}</label>}
        {bundle && <BundleFields products={products} current={product?.bundleItems} />}
        {error && <p role="alert">{t(error)}</p>}
        <button type="submit" className="product-add">{t(saving ? 'saving' : 'save')}</button>
        <button type="button" onClick={onCancel}>{t('cancel')}</button>
      </fieldset>
    </form>
  );
}
