import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterAll, afterEach, beforeAll, vi } from 'vitest';
import '../shared/i18n/setup';
import '../app/translations';
import { server } from '../mocks/server';
import { fakeHub } from './fakeHub';

// Testlerde gerçek SignalR bağlantısı açılmaz.
vi.mock('@microsoft/signalr', async (importActual) => ({
  ...(await importActual<typeof import('@microsoft/signalr')>()),
  HubConnectionBuilder: (await import('./fakeHub')).FakeHubConnectionBuilder,
}));

// jsdom'da göreli adres (/api/...) çözülebilsin diye.
const origin = 'http://localhost';
const originalFetch = globalThis.fetch;
globalThis.fetch = (input: RequestInfo | URL, init?: RequestInit) =>
  originalFetch(typeof input === 'string' && input.startsWith('/') ? `${origin}${input}` : input, init);

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }));
afterEach(() => {
  cleanup();
  server.resetHandlers();
  fakeHub.reset();
});
afterAll(() => server.close());
