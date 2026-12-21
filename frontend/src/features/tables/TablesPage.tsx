// /yonetim/masalar · Masa ekleme, numara değiştirme ve pasifleştirme (#207, docs/CONTRACT.md Bölüm 5.4).

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import type { Table } from '../../shared/contract';
import { useTables } from '../kasa/useTables';
import { createTable, updateTable } from './api';
import { tableErrorKey } from './tableError';
import { TableNumberForm } from './TableNumberForm';
import '../kasa/kasa.css';
import '../kasa/bill.css';
import './tablesAdmin.css';
import './translations';

export function TablesPage() {
  const { t } = useTranslation('tables');
  const { tables, failed, reload } = useTables();
  const [editing, setEditing] = useState<number | null>(null);
  const [added, setAdded] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<ReturnType<typeof tableErrorKey> | null>(null);

  /** Yanıtı kaybolan değişiklik yapılmış olabilir: sonuç ne olursa olsun liste yenilenir. */
  async function change(request: () => Promise<Table>, onDone: () => void) {
    setBusy(true);
    setError(null);
    try {
      await request();
      onDone();
    } catch (caught) {
      setError(tableErrorKey(caught));
    } finally {
      setBusy(false);
      reload();
    }
  }

  return (
    <div className="kasa-page">
      <Link className="bill-back back-to-admin" to="/yonetim">← {t('back')}</Link>
      <h1 className="bill-title">{t('title')}</h1>
      {error && <p className="load-error" role="alert">{t(error)}</p>}
      <div className="page-columns page-columns--form">
        <section className="bill-card" aria-label={t('add')}>
          <h2>{t('add')}</h2>
          {/* Masa eklenince alan boşalır. */}
          <TableNumberForm key={added} label={t('number')} submitLabel={t('add')} busy={busy}
            onSubmit={(no) => change(() => createTable(no), () => setAdded((count) => count + 1))} />
        </section>
        <div>
          {failed && (
            <div className="load-error" role="alert">
              <span>{t(tables ? 'reloadFailed' : 'loadFailed')}</span>
              <button type="button" onClick={reload}>{t('retry')}</button>
            </div>
          )}
          {!tables && !failed && <p className="pending__note">{t('loading')}</p>}
          {tables?.length === 0 && <p className="pending__note">{t('empty')}</p>}
          <ul className="admin-list">
            {tables?.map((table) => (
              <li key={table.id} className="admin-row" aria-label={t('table', { no: table.no })}>
                <h2>
                  {t('table', { no: table.no })} <small className="pending__note">{t(stateKey(table))}</small>
                </h2>
                {editing === table.id ? (
                  <TableNumberForm label={t('newNumber')} submitLabel={t('save')} initial={table.no} busy={busy}
                    onSubmit={(no) => change(() => updateTable(table.id, { no }), () => setEditing(null))}
                    onCancel={() => setEditing(null)} />
                ) : (
                  <div className="order-actions__row">
                    <Link className="button-link" to={`/yonetim/masalar/${table.id}/qr`}>{t('qr')}</Link>
                    <button type="button" disabled={busy} onClick={() => setEditing(table.id)}>{t('edit')}</button>
                    <button type="button" disabled={busy}
                      onClick={() => change(() => updateTable(table.id, { isActive: !table.isActive }), () => {})}>
                      {t(table.isActive ? 'deactivate' : 'activate')}
                    </button>
                  </div>
                )}
              </li>
            ))}
          </ul>
        </div>
      </div>
    </div>
  );
}

function stateKey(table: Table) {
  if (!table.isActive) return 'state.inactive';
  return table.openBillId === null ? 'state.empty' : 'state.openBill';
}
