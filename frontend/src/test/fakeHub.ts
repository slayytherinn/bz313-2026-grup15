// Testlerde SignalR sunucusunun yerine geçer (setup.ts). Gerçek ağ bağlantısı açılmaz;
// test, sunucudan olay gelmiş gibi `fakeHub.current.emit(...)` çağırır.

import type { HubEvent } from '../shared/contract';

type Handler = (payload: unknown) => void;

class FakeConnection {
  state = 'Disconnected';
  private handlers = new Map<string, Handler>();

  constructor(readonly getToken: () => string) {}

  on(event: string, handler: Handler) {
    this.handlers.set(event, handler);
  }
  onreconnecting() {}
  onreconnected() {}
  onclose() {}

  async start() {
    await fakeHub.beforeStart();
    this.state = 'Connected';
  }
  async stop() {
    this.state = 'Disconnected';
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
