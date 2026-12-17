// Personel ekleme ve düzenleme alanları. Sınırlar: docs/CONTRACT.md Bölüm 1.3.

import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { StaffRole } from '../../shared/contract';
import type { NewStaff, StaffAccount } from './api';

const USERNAME = /^[a-zA-Z\d._]{3,32}$/;
const PASSWORD_MIN = 8;

interface Props {
  /** Verilirse o hesap düzenlenir: kullanıcı adı değişmez, parola boş bırakılabilir. */
  account?: StaffAccount;
  /** Yönetici kendi rolünü değiştiremez; yoksa panele bir daha giremeyebilir. */
  isSelf?: boolean;
  busy: boolean;
  onSubmit: (values: NewStaff) => void;
  onCancel?: () => void;
}

export function StaffForm({ account, isSelf = false, busy, onSubmit, onCancel }: Props) {
  const { t } = useTranslation('staff');
  const [username, setUsername] = useState(account?.username ?? '');
  const [fullName, setFullName] = useState(account?.fullName ?? '');
  const [role, setRole] = useState<StaffRole>(account?.role ?? StaffRole.Cashier);
  const [password, setPassword] = useState('');
  const [invalid, setInvalid] = useState<'username' | 'fullName' | 'password' | null>(null);

  function check() {
    if (!account && !USERNAME.test(username.trim())) return 'username';
    if (!fullName.trim()) return 'fullName';
    if (password.length < PASSWORD_MIN && !(account && password === '')) return 'password';
    return null;
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const problem = check();
    setInvalid(problem);
    if (!problem) onSubmit({ username: username.trim(), fullName: fullName.trim(), role, password });
  }

  return (
    <form className="staff-form" onSubmit={handleSubmit} noValidate>
      {!account && (
        <label>
          {t('username')}
          <input autoComplete="off" autoCapitalize="none" maxLength={32} value={username}
            onChange={(event) => setUsername(event.target.value)} />
        </label>
      )}
      <label>
        {t('fullName')}
        <input autoComplete="off" maxLength={100} value={fullName} onChange={(event) => setFullName(event.target.value)} />
      </label>
      {!isSelf && (
        <label>
          {t('role')}
          <select value={role} onChange={(event) => setRole(event.target.value as StaffRole)}>
            {Object.values(StaffRole).map((value) => <option key={value} value={value}>{t(`roles.${value}`)}</option>)}
          </select>
        </label>
      )}
      <label>
        {t(account ? 'newPassword' : 'password')}
        <input type="password" autoComplete="new-password" value={password}
          onChange={(event) => setPassword(event.target.value)} />
      </label>
      {invalid && <p className="order-actions__error" role="alert">{t(`invalid.${invalid}`)}</p>}
      <div className="order-actions__row">
        <button type="submit" className="order-actions__approve" disabled={busy}>{t(account ? 'save' : 'add')}</button>
        {onCancel && <button type="button" disabled={busy} onClick={onCancel}>{t('cancel')}</button>}
      </div>
    </form>
  );
}
