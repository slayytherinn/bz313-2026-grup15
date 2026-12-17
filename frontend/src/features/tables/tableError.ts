// Masa yönetimi hatalarının metni (docs/CONTRACT.md Bölüm 5.4).

import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';

const KEYS = {
  [ErrorCodes.ValidationFailed]: 'error.number',
  [ErrorCodes.DuplicateValue]: 'error.duplicate',
  [ErrorCodes.TableHasOpenBill]: 'error.openBill',
  [ErrorCodes.NotFound]: 'error.notFound',
  [ErrorCodes.ForbiddenRole]: 'error.forbidden',
} as const;

export function tableErrorKey(error: unknown) {
  if (error instanceof NetworkError) return 'error.network';
  const code = error instanceof ApiError ? error.code : undefined;
  return (code && KEYS[code as keyof typeof KEYS]) || 'error.failed';
}
