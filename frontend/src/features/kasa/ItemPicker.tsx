// Ürün seçerek ödeme: ödenmemiş satırlardan adet seçilir (H4, docs/CONTRACT.md Bölüm 4, madde 40–42).

import { useTranslation } from 'react-i18next';
import type { BillItem } from '../../shared/contract';
import { pickLocalized } from '../../shared/i18n/localized';
import { QuantityRow } from './QuantityRow';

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
        const selected = selection[id] ?? 0;
        const unpaid = unpaidQuantity(item);
        return (
          <QuantityRow key={id} name={pickLocalized(item.productName, i18n.language)} quantity={selected} max={unpaid}
            text={t('bill.pay.selected', { selected, unpaid })}
            onChange={(quantity) => onChange({ ...selection, [id]: quantity })} />
        );
      })}
    </ul>
  );
}
