// Ödeme iptali ve düzeltmesi hatalarının metni (docs/CONTRACT.md Bölüm 5.3; Bölüm 4, madde 36–39, 45).

import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';

const KEYS = {
  [ErrorCodes.InvalidApprovalPin]: 'paymentChange.wrongPin',
  [ErrorCodes.PaymentAlreadyCancelled]: 'paymentChange.alreadyCancelled',
  [ErrorCodes.PaymentOutsideBusinessDay]: 'paymentChange.outsideDay',
  [ErrorCodes.BusinessDayClosed]: 'paymentChange.dayClosed',
  [ErrorCodes.TableHasOpenBill]: 'paymentChange.tableHasOpenBill',
  [ErrorCodes.TableInactive]: 'paymentChange.tableInactive',
  [ErrorCodes.ForbiddenRole]: 'paymentChange.forbidden',
  [ErrorCodes.ValidationFailed]: 'paymentChange.invalid',
} as const;

/** kasa.paymentChange altındaki metnin anahtarı. */
export function paymentChangeErrorKey(error: unknown) {
  if (error instanceof NetworkError) return 'paymentChange.network';
  const code = error instanceof ApiError ? error.code : undefined;
  return (code && KEYS[code as keyof typeof KEYS]) || 'paymentChange.failed';
}
