// Adedi − ve + ile değişen ürün satırı: ürün seçerek ödeme (H4) ve sipariş düzeltme (H10).

import { useTranslation } from 'react-i18next';

interface Props {
  name: string;
  quantity: number;
  max: number;
  /** Adet yerine gösterilecek yazı (ör. "1 / 2"). */
  text?: string;
  onChange: (quantity: number) => void;
}

export function QuantityRow({ name, quantity, max, text, onChange }: Props) {
  const { t } = useTranslation('kasa');
  return (
    <li className="order-line quantity-row" aria-label={name}>
      <span className="order-line__name">{name}</span>
      <button type="button" aria-label={t('quantity.less', { name })} disabled={quantity === 0}
        onClick={() => onChange(quantity - 1)}>−</button>
      <span>{text ?? quantity}</span>
      <button type="button" aria-label={t('quantity.more', { name })} disabled={quantity >= max}
        onClick={() => onChange(quantity + 1)}>+</button>
    </li>
  );
}
