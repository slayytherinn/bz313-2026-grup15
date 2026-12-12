// Arka uçtan gelen hata yanıtı (docs/CONTRACT.md Bölüm 1.1).
// Kullanıcıya gösterilecek mesaj `code` alanına göre seçilir; `title` yalnızca yedektir.

export interface ProblemDetails {
  status: number;
  title?: string;
  code?: string;
  detail?: string;
  details?: unknown;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string | undefined;
  readonly problem: ProblemDetails;

  constructor(problem: ProblemDetails) {
    super(problem.title ?? `HTTP ${problem.status}`);
    this.name = 'ApiError';
    this.status = problem.status;
    this.code = problem.code;
    this.problem = problem;
  }
}

/** Bağlantı kurulamadığında (sunucuya ulaşılamadı) fırlatılır. */
export class NetworkError extends Error {
  constructor(cause?: unknown) {
    super('Sunucuya ulaşılamadı.');
    this.name = 'NetworkError';
    this.cause = cause;
  }
}

export function isApiError(error: unknown, code?: string): error is ApiError {
  return error instanceof ApiError && (code === undefined || error.code === code);
}
