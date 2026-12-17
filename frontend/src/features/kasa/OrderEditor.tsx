// Sipariş düzeltme formu (H10, docs/CONTRACT.md Bölüm 4, madde 10): adetler ve neden.
// Adet 0, ürünün siparişten çıkarılmasıdır. Yeni tutarı sunucu hesaplar.

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { MAX_ITEM_QUANTITY, type EditedLine } from './api';
import { QuantityRow } from './QuantityRow';
import { ReasonForm } from './ReasonForm';

export interface EditableLine {
  id: number;
  name: string;
  quantity: number;
}

interface Props {
  lines: EditableLine[];
  busy: boolean;
  /** Bütün ürünler 0 yapılınca gösterilir ve form gönderilemez; verilmezse denetimi sunucu yapar. */
  emptyHint?: string;
  onSubmit: (items: EditedLine[], reason: string) => void;
  onCancel: () => void;
}

export function OrderEditor({ lines, busy, emptyHint, onSubmit, onCancel }: Props) {
  const { t } = useTranslation('kasa');
  const [quantities, setQuantities] = useState<Record<number, number>>({});

  const quantityOf = (line: EditableLine) => quantities[line.id] ?? line.quantity;
  const changed = lines.filter((line) => quantityOf(line) !== line.quantity);
  const empty = emptyHint !== undefined && lines.every((line) => quantityOf(line) === 0);

  return (
    <ReasonForm
      label={t('change.reason')}
      submitLabel={t('change.save')}
      submitStyle="approve"
      busy={busy}
      disabled={changed.length === 0 || empty}
      onSubmit={(reason) =>
        onSubmit(changed.map((line) => ({ orderItemId: line.id, quantity: quantityOf(line) })), reason)}
      onCancel={onCancel}
    >
      <fieldset className="order-editor" disabled={busy}>
        <legend>{t('change.quantities')}</legend>
        <ul className="bill-lines">
          {lines.map((line) => (
            <QuantityRow key={line.id} name={line.name} quantity={quantityOf(line)} max={MAX_ITEM_QUANTITY}
              onChange={(quantity) => setQuantities({ ...quantities, [line.id]: quantity })} />
          ))}
        </ul>
        {empty && <p className="pending__note">{emptyHint}</p>}
      </fieldset>
    </ReasonForm>
  );
}
