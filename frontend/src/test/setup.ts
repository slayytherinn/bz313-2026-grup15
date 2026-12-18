import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterAll, afterEach, beforeAll, vi } from 'vitest';
import '../shared/i18n/setup';
import '../app/translations';
import { server } from '../mocks/server';
import { resetProducts } from '../mocks/handlers/products';
import { fakeHub } from './fakeHub';

// Testler paralel çalışırken yoğun bir bilgisayarda ekranın ilk açılışı varsayılan 1 saniyeyi aşabiliyor.
// Beklenen şey görününce test hemen devam eder; süre yalnızca üst sınırdır.
configure({ asyncUtilTimeout: 5_000 });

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
  resetProducts();
  fakeHub.reset();
});
afterAll(() => server.close());
