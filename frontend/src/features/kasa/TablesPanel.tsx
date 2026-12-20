// Masalar paneli: her masanın durumu ve kalan tutarı; açık adisyonu olan masaya basınca adisyon açılır (H4, H5).

import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { formatMoney } from '../../shared/api/format';
import type { Table } from '../../shared/contract';
import type { Tables } from './useTables';
import './tables.css';

export function TablesPanel({ tables, failed, reload }: Tables) {
  const { t } = useTranslation('kasa');
  return (
    <section className="tables" aria-labelledby="tables-title">
      <h2 id="tables-title" className="pending__title">{t('tables.title')}</h2>
      {failed && (
        <div className="load-error" role="alert">
          <span>{t(tables ? 'tables.reloadFailed' : 'tables.loadFailed')}</span>
          <button type="button" onClick={reload}>{t('retry')}</button>
        </div>
      )}
      {!tables && !failed && <p className="pending__note">{t('tables.loading')}</p>}
      {tables?.length === 0 && <p className="pending__note">{t('tables.empty')}</p>}
      <ul className="table-grid">
        {tables?.map((table) => <li key={table.id}><TableTile table={table} /></li>)}
      </ul>
    </section>
  );
}

function TableTile({ table }: { table: Table }) {
  const { t } = useTranslation('kasa');
  const className = `table-tile table-tile--${table.isActive ? table.status.toLowerCase() : 'inactive'}`;
  const content: ReactNode = (
    <>
      <strong>{t('table', { no: table.no })}</strong>
      <span>{t(table.isActive ? `tables.status.${table.status}` : 'tables.inactive')}</span>
      {table.openBillId !== null && <span>{t('tables.remaining', { amount: formatMoney(table.remaining) })}</span>}
      {table.hasOpenWaiterCall && <span className="table-tile__call">{t('tables.waiterCall')}</span>}
    </>
  );
  return table.openBillId === null
    ? <div className={className}>{content}</div>
    : <Link className={className} to={`/kasa/adisyon/${table.openBillId}`}>{content}</Link>;
}
