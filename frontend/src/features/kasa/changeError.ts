// Düzeltme ve iptal hatalarının metni (docs/CONTRACT.md Bölüm 5.3).

import { isApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';

/** kasa.change altındaki metnin anahtarı. */
export function changeErrorKey(error: unknown) {
  if (error instanceof NetworkError) return 'change.network';
  if (isApiError(error, ErrorCodes.TotalBelowPaid)) return 'change.belowPaid';
  if (isApiError(error, ErrorCodes.OrderNotEditable)) return 'change.notEditable';
  if (isApiError(error, ErrorCodes.ValidationFailed)) return 'change.invalid';
  if (isApiError(error, ErrorCodes.ForbiddenRole)) return 'change.forbidden';
  return 'change.failed';
}
