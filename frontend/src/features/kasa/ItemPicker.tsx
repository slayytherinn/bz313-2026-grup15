// Ürün seçerek ödeme: ödenmemiş satırlardan adet seçilir (H4, docs/CONTRACT.md Bölüm 4, madde 40–42).

import { useTranslation } from 'react-i18next';
import type { BillItem } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';

/** Seçilen adetler; anahtar orderItemId. */
export type Selection = Record<number, number>;

/** Satırın ürün seçilerek ödenmemiş adedi. */
export const unpaidQuantity = (item: BillItem) => item.quantity - item.paidQuantity;

interface Props {
  items: BillItem[];
  selection: Selection;
  onChange: (selection: Selection) => void;
}

export function ItemPicker({ items, selection, onChange }: Props) {
  const { t, i18n } = useTranslation('kasa');
  return (
    <ul className="bill-lines">
      {items.map((item) => {
        const id = item.orderItemId;
        const name = pickLocalized(item.productName, i18n.language);
        const selected = selection[id] ?? 0;
        const step = (change: number) => onChange({ ...selection, [id]: selected + change });
        return (
          <li key={id} className="order-line" aria-label={name}>
            <span className="order-line__name">{name}</span>
            <button type="button" aria-label={t('bill.pay.less', { name })} disabled={selected === 0}
              onClick={() => step(-1)}>−</button>
            <span>{t('bill.pay.selected', { selected, unpaid: unpaidQuantity(item) })}</span>
            <button type="button" aria-label={t('bill.pay.more', { name })} disabled={selected >= unpaidQuantity(item)}
              onClick={() => step(1)}>+</button>
          </li>
        );
      })}
    </ul>
  );
}
