// Aktarılacak ürünler ve hedef masa (H17, docs/CONTRACT.md Bölüm 4, madde 20, 22, 23).

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import type { Bill } from '../../shared/contract';
import type { TransferRequest } from './api';
import { ItemPicker, type Selection } from './ItemPicker';
import { useTables } from './useTables';

interface Props {
  bill: Bill;
  busy: boolean;
  onSubmit: (request: TransferRequest) => void;
  onCancel: () => void;
}

export function TransferForm({ bill, busy, onSubmit, onCancel }: Props) {
  const { t } = useTranslation('kasa');
  const { tables, failed, reload } = useTables();
  const [targetTableId, setTargetTableId] = useState('');
  const [all, setAll] = useState(true);
  const [selection, setSelection] = useState<Selection>({});

  const items = Object.entries(selection)
    .filter(([, quantity]) => quantity > 0)
    .map(([id, quantity]) => ({ orderItemId: Number(id), quantity }));

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSubmit({ targetTableId: Number(targetTableId), ...(all ? { allItems: true } : { items }) });
    // Yanıtı kaybolan aktarma gerçekleşmiş olabilir: aynı adetler yanlışlıkla ikinci kez gönderilmesin.
    setSelection({});
  }

  return (
    <form onSubmit={handleSubmit}>
      {failed && (
        <div className="load-error" role="alert">
          <span>{t('tables.loadFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      <fieldset className="segment" disabled={busy}>
        <legend>{t('transfer.what')}</legend>
        <label><input type="radio" name="transfer-what" checked={all} onChange={() => setAll(true)} /> {t('transfer.all')}</label>
        <label>
          <input type="radio" name="transfer-what" checked={!all} onChange={() => setAll(false)} /> {t('transfer.some')}
        </label>
      </fieldset>
      <fieldset className="transfer__options" disabled={busy}>
        {!all && <ItemPicker items={bill.items} selection={selection} onChange={setSelection} />}
        <label className="transfer__target">
          {t('transfer.target')}
          <select value={targetTableId} onChange={(event) => setTargetTableId(event.target.value)}>
            <option value="">{t('transfer.choose')}</option>
            {tables?.filter((table) => table.isActive && table.no !== bill.tableNo).map((table) => (
              <option key={table.id} value={table.id}>
                {t('table', { no: table.no })} · {t(`tables.status.${table.status}`)}
              </option>
            ))}
          </select>
        </label>
      </fieldset>
      <div className="order-actions__row">
        <button type="submit" className="order-actions__approve"
          disabled={busy || !targetTableId || (!all && items.length === 0)}>
          {t('transfer.submit')}
        </button>
        <button type="button" disabled={busy} onClick={onCancel}>{t('rejectCancel')}</button>
      </div>
    </form>
  );
}
