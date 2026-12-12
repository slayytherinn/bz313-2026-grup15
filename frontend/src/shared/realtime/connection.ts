// SignalR bağlantısı (docs/CONTRACT.md Bölüm 7).
// - Hub adresi /hubs/restaurant; token ?access_token= ile gider.
// - İstemci hub'a olay göndermez, yalnızca dinler.
// - Bağlantı koparsa kendiliğinden yeniden bağlanır; yeniden bağlanınca ekranlar
//   listelerini REST ile yeniden yüklemelidir (Bölüm 7.2, H5).

import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
} from '@microsoft/signalr';

export type ConnectionStatus = 'connecting' | 'online' | 'reconnecting' | 'offline';

export interface RealtimeOptions {
  getToken: () => string | null;
  onStatusChange: (status: ConnectionStatus) => void;
  /** Bağlantı koptuktan sonra geri gelince çağrılır: listeler REST ile yeniden yüklenir. */
  onReconnected?: () => void;
}

export const HUB_PATH = '/hubs/restaurant';

export function createRealtimeConnection(options: RealtimeOptions): HubConnection {
  const connection = new HubConnectionBuilder()
    .withUrl(HUB_PATH, { accessTokenFactory: () => options.getToken() ?? '' })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  connection.onreconnecting(() => options.onStatusChange('reconnecting'));
  connection.onreconnected(() => {
    options.onStatusChange('online');
    options.onReconnected?.();
  });
  connection.onclose(() => options.onStatusChange('offline'));

  return connection;
}

export async function startRealtime(
  connection: HubConnection,
  onStatusChange: (status: ConnectionStatus) => void,
): Promise<void> {
  if (connection.state !== HubConnectionState.Disconnected) return;
  onStatusChange('connecting');
  try {
    await connection.start();
    onStatusChange('online');
  } catch {
    onStatusChange('offline');
  }
}
