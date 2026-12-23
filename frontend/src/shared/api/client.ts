// Bütün REST çağrıları bu istemciden geçer (docs/CONTRACT.md Bölüm 1 ve 5).
// - Adresler göreli: /api/... (geliştirmede Vite proxy arka uca yönlendirir).
// - Token varsa `Authorization: Bearer <token>` eklenir.
// - Hata yanıtları ApiError olarak fırlatılır; ekran mesajı `code` alanından seçilir.
// - Sipariş gönderme ve ödeme kaydında `idempotencyKey` verilmelidir (Bölüm 1).

import { ApiError, NetworkError, type ProblemDetails } from './problem';

type TokenProvider = () => string | null;

let tokenProvider: TokenProvider = () => null;

/** Hangi token'ın kullanılacağını belirler (personel girişi ya da masa oturumu). */
export function setTokenProvider(provider: TokenProvider): void {
  tokenProvider = provider;
}

/** Güncel token; canlı bağlantı (SignalR) da aynı oturumu kullanır. */
export function getAuthToken(): string | null {
  return tokenProvider();
}

let unauthorizedHandler: (token: string) => void = () => {};

/**
 * Token'la gönderilen bir istek 401 dönerse (token süresi doldu ya da geçersiz) o token'la
 * çağrılır. Oturumu tutan katman, token hâlâ kendi güncel token'ıysa oturumu kapatır;
 * eski bir oturumdan ya da başka bir oturum türünden kalan istek yeni oturumu kapatmaz.
 */
export function setUnauthorizedHandler(handler: (token: string) => void): void {
  unauthorizedHandler = handler;
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH';
  body?: unknown;
  /** Aynı işlem tekrar gönderilirse aynı anahtar kullanılmalı; bkz. newIdempotencyKey(). */
  idempotencyKey?: string;
  signal?: AbortSignal;
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers = new Headers({ Accept: 'application/json' });
  const token = tokenProvider();
  if (token) headers.set('Authorization', `Bearer ${token}`);
  if (options.idempotencyKey) headers.set('Idempotency-Key', options.idempotencyKey);

  let body: BodyInit | undefined;
  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers.set('Content-Type', 'application/json');
    body = JSON.stringify(options.body);
  }

  let response: Response;
  try {
    response = await fetch(`/api${path}`, {
      method: options.method ?? 'GET',
      headers,
      body,
      signal: options.signal,
    });
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error;
    throw new NetworkError(error);
  }

  if (!response.ok) {
    if (response.status === 401 && token) unauthorizedHandler(token);
    throw new ApiError(await readProblem(response));
  }

  if (response.status === 204) return undefined as T;
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    const problem = (await response.json()) as Partial<ProblemDetails>;
    return { ...problem, status: response.status };
  } catch {
    return { status: response.status, title: response.statusText };
  }
}

/** Her yeni işlem için bir kez üretilir; aynı işlemin tekrar denemesinde aynısı gönderilir. */
export function newIdempotencyKey(): string {
  // Tarayıcı randomUUID'yi yalnızca https ve localhost'ta verir; telefondan http://IP ile girilince yoktur.
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40; // UUID sürüm 4
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
  return hex.replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, '$1-$2-$3-$4-$5');
}
