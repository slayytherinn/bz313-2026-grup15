import { useTranslation } from 'react-i18next';
import { pickLocalized } from '../../shared/i18n/localized';
import type { EditableProduct } from './parseProductList';

export function readBundle(data: FormData, products: EditableProduct[]) {
  const items = [];
  for (const product of products) {
    const value = data.get('qty-' + product.id);
    if (!value) continue;
    if (product.bundleItems || typeof value !== 'string' || !/^([1-9]|10)$/.test(value)) return;
    items.push({ productId: product.id, quantity: Number(value) });
  }
  return items.length >= 2 && items.length <= 10 ? items : undefined;
}

interface Props {
  products: EditableProduct[];
  current?: EditableProduct['bundleItems'];
}

export function BundleFields({ products, current }: Props) {
  const { t, i18n } = useTranslation('products');
  return (
    <fieldset>
      <legend>{t('bundle')}</legend>
      <p>{t('bundleRule')}</p>
      <div className="product-fields">
        {products.filter(p => !p.bundleItems).map(p => (
          <label key={p.id}>{pickLocalized(p.name, i18n.language)}
            <input inputMode="numeric" name={'qty-' + p.id}
              defaultValue={current?.find(item => item.productId === p.id)?.quantity} />
          </label>
        ))}
      </div>
    </fieldset>
  );
}
