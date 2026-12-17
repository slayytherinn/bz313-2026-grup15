// "Masa 5 garson çağırıyor" uyarıları (H7). Çağrıyı kasa ekranını açabilen her personel kapatır (Bölüm 5.3).

import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatTime } from '../../shared/api/format';
import { isApiError, NetworkError } from '../../shared/api/problem';
import type { WaiterCalledPayload } from '../../shared/contract';
import { closeWaiterCall } from './api';

interface WaiterCallsProps {
  calls: WaiterCalledPayload[];
  onClosed: (callId: number) => void;
}

export function WaiterCalls({ calls, onClosed }: WaiterCallsProps) {
  return calls.map((call) => <WaiterCall key={call.callId} call={call} onClosed={() => onClosed(call.callId)} />);
}

function WaiterCall({ call, onClosed }: { call: WaiterCalledPayload; onClosed: () => void }) {
  const { t } = useTranslation('kasa');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<'call.network' | 'call.failed' | null>(null);
  const text = t('call.text', { no: call.tableNo });

  async function close() {
    setBusy(true);
    setError(null);
    try {
      await closeWaiterCall(call.callId);
    } catch (caught) {
      // 404: çağrı artık yok; uyarının kalması için neden kalmadı.
      if (!isApiError(caught) || caught.status !== 404) {
        setError(caught instanceof NetworkError ? 'call.network' : 'call.failed');
        setBusy(false);
        return;
      }
    }
    onClosed();
  }

  return (
    <div className="load-error load-error--notice" role="alert" aria-label={text}>
      <span>
        <strong>{text}</strong> <time dateTime={call.createdAt}>{formatTime(call.createdAt)}</time>
        {error && <><br />{t(error)}</>}
      </span>
      <button type="button" disabled={busy} onClick={close}>{t('call.done')}</button>
    </div>
  );
}
