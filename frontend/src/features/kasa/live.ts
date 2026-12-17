// Kasa ekranlarının canlı bağlantısı (docs/CONTRACT.md Bölüm 7). Bağlantı kurulamazsa yeniden denenir.

import { getAuthToken } from '../../shared/api/client';
import { HubEvents, type HubEvent } from '../../shared/contract';
import { createRealtimeConnection, startRealtime, type ConnectionStatus } from '../../shared/realtime/connection';
import { checkSession } from './api';
import { recordPrintJob } from './printAlertStore';

/** Bağlantı hiç kurulamadıysa ya da SignalR denemeyi bıraktıysa bu kadar sonra yeniden denenir. */
export const RETRY_MS = 5_000;

interface LiveOptions {
  events: Partial<Record<HubEvent, (payload: never) => void>>;
  onStatus: (online: boolean) => void;
  /** Bağlantı her kurulduğunda: kopukken gelen olaylar tekrar gönderilmez (Bölüm 7.2), veri REST ile yenilenir. */
  onOnline: () => void;
}

/** Bağlanır ve olayları dinler; dönen işlev bağlantıyı kapatır. */
export function connectLive({ events, onStatus, onOnline }: LiveOptions): () => void {
  let active = true;
  let retry: ReturnType<typeof setTimeout> | undefined;

  function handleStatus(status: ConnectionStatus) {
    if (!active || status === 'connecting') return;
    onStatus(status === 'online');
    if (status === 'online') onOnline();
    if (status === 'offline') {
      checkSession();
      retry = setTimeout(connect, RETRY_MS);
    }
  }

  function connect() {
    void startRealtime(connection, handleStatus);
  }

  const connection = createRealtimeConnection({ getToken: getAuthToken, onStatusChange: handleStatus });
  for (const [event, handler] of Object.entries(events)) {
    connection.on(event, handler as (payload: unknown) => void);
  }
  // Fiş uyarısı, kasiyer hangi kasa ekranında olursa olsun kaydedilir (H6).
  connection.on(HubEvents.PrintJobStatusChanged, recordPrintJob);
  connect();

  return () => {
    active = false;
    clearTimeout(retry);
    void connection.stop();
  };
}
