// Testlerde SignalR sunucusunun yerine geçer (setup.ts). Gerçek ağ bağlantısı açılmaz;
// test, sunucudan olay gelmiş gibi `fakeHub.current.emit(...)` çağırır.

import type { HubEvent } from '../shared/contract';

type Handler = (payload: unknown) => void;

class FakeConnection {
  state = 'Disconnected';
  private handlers = new Map<string, Handler>();
  private notify = { reconnecting: () => {}, reconnected: () => {}, closed: () => {} };

  constructor(readonly getToken: () => string) {}

  on(event: string, handler: Handler) {
    this.handlers.set(event, handler);
  }
  onreconnecting(handler: () => void) {
    this.notify.reconnecting = handler;
  }
  onreconnected(handler: () => void) {
    this.notify.reconnected = handler;
  }
  onclose(handler: () => void) {
    this.notify.closed = handler;
  }

  async start() {
    await fakeHub.beforeStart();
    this.state = 'Connected';
  }
  async stop() {
    this.state = 'Disconnected';
  }

  /** Bağlantı koptu; SignalR kendiliğinden yeniden bağlanmayı deniyor. */
  drop() {
    this.state = 'Reconnecting';
    this.notify.reconnecting();
  }
  /** Kopan bağlantı geri geldi. */
  comeBack() {
    this.state = 'Connected';
    this.notify.reconnected();
  }
  /** SignalR yeniden bağlanmayı denemekten vazgeçti. */
  giveUp() {
    this.state = 'Disconnected';
    this.notify.closed();
  }

  emit(event: HubEvent, payload: unknown) {
    this.handlers.get(event)?.(payload);
  }
}

export class FakeHubConnectionBuilder {
  private getToken = () => '';

  withUrl(_url: string, options: { accessTokenFactory: () => string }) {
    this.getToken = options.accessTokenFactory;
    return this;
  }
  withAutomaticReconnect() {
    return this;
  }
  configureLogging() {
    return this;
  }
  build() {
    fakeHub.current = new FakeConnection(this.getToken);
    return fakeHub.current;
  }
}

export const fakeHub = {
  /** En son açılan bağlantı. */
  current: null as unknown as FakeConnection,
  /** Bağlantının kurulmasını geciktirmek ya da başarısız yapmak için değiştirilir. */
  beforeStart: async (): Promise<void> => {},
  reset() {
    this.current = null as unknown as FakeConnection;
    this.beforeStart = async () => {};
  },
};
