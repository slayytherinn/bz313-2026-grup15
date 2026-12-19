// /yonetim/personel · Personel hesapları ve yönetici onay PIN'i (docs/CONTRACT.md Bölüm 5.4).

import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { useAuth } from '../auth/AuthProvider';
import { createStaff, getStaff, updateStaff, type StaffAccount } from './api';
import { ApprovalPinForm } from './ApprovalPinForm';
import { staffErrorKey } from './staffError';
import { StaffForm } from './StaffForm';
import '../kasa/kasa.css';
import '../kasa/bill.css';
import '../tables/tablesAdmin.css';
import './staff.css';
import './translations';

export function StaffPage() {
  const { t } = useTranslation('staff');
  const { user } = useAuth();
  const [accounts, setAccounts] = useState<StaffAccount[] | null>(null);
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const [editing, setEditing] = useState<number | null>(null);
  const [added, setAdded] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<ReturnType<typeof staffErrorKey> | null>(null);

  useEffect(() => {
    const request = new AbortController();
    const { signal } = request;
    getStaff(signal)
      .then((loaded) => {
        if (signal.aborted) return;
        setAccounts(loaded);
        setFailed(false);
      })
      .catch(() => {
        if (!signal.aborted) setFailed(true);
      });
    return () => request.abort();
  }, [attempt]);

  const reload = () => setAttempt((count) => count + 1);

  /** Yanıtı kaybolan değişiklik yapılmış olabilir: sonuç ne olursa olsun liste yenilenir. */
  async function change(request: () => Promise<StaffAccount>, onDone: () => void) {
    setBusy(true);
    setError(null);
    try {
      await request();
      onDone();
    } catch (caught) {
      setError(staffErrorKey(caught));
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
        <div>
          <section className="bill-card" aria-label={t('add')}>
            <h2>{t('add')}</h2>
            {/* Personel eklenince alanlar boşalır. */}
            <StaffForm key={added} busy={busy}
              onSubmit={(values) => change(() => createStaff(values), () => setAdded((count) => count + 1))} />
          </section>
          <ApprovalPinForm />
        </div>
        <div>
          {failed && (
            <div className="load-error" role="alert">
              <span>{t(accounts ? 'reloadFailed' : 'loadFailed')}</span>
              <button type="button" onClick={reload}>{t('retry')}</button>
            </div>
          )}
          {!accounts && !failed && <p className="pending__note">{t('loading')}</p>}
          <ul className="admin-list">
            {accounts?.map((account) => {
              const isSelf = account.id === user?.id;
              return (
                <li key={account.id} className="admin-row" aria-label={account.username}>
                  <div className="admin-row__main">
                    <h2>{account.fullName}</h2>
                    <p className="pending__note">
                      {`${account.username} · ${t(`roles.${account.role}`)}${account.isActive ? '' : ` · ${t('inactive')}`}`}
                    </p>
                  </div>
                  {editing === account.id ? (
                    <StaffForm account={account} isSelf={isSelf} busy={busy} onCancel={() => setEditing(null)}
                      onSubmit={({ fullName, role, password }) =>
                        change(() => updateStaff(account.id, {
                          fullName, ...(!isSelf && { role }), ...(password && { newPassword: password }),
                        }), () => setEditing(null))} />
                  ) : (
                    <div className="order-actions__row">
                      <button type="button" disabled={busy} onClick={() => setEditing(account.id)}>{t('edit')}</button>
                      {/* Yönetici kendi hesabını kapatamaz; yoksa panele bir daha giremeyebilir. */}
                      {!isSelf && (
                        <button type="button" disabled={busy}
                          onClick={() => change(() => updateStaff(account.id, { isActive: !account.isActive }), () => {})}>
                          {t(account.isActive ? 'deactivate' : 'activate')}
                        </button>
                      )}
                    </div>
                  )}
                </li>
              );
            })}
          </ul>
        </div>
      </div>
    </div>
  );
}
