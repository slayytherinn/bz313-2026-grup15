// Masa aktarma hatalarının metni (docs/CONTRACT.md Bölüm 5.3; Bölüm 4, madde 20–23).

import { ApiError, NetworkError } from '../../shared/api/problem';
import { ErrorCodes } from '../../shared/contract';

const KEYS = {
  [ErrorCodes.BillHasPayments]: 'transfer.hasPayments',
  [ErrorCodes.BillHasPendingOrders]: 'transfer.hasPendingOrders',
  [ErrorCodes.BillClosed]: 'transfer.billClosed',
  [ErrorCodes.OrderItemNotTransferable]: 'transfer.itemsChanged',
  [ErrorCodes.TableInactive]: 'transfer.tableInactive',
  [ErrorCodes.ForbiddenRole]: 'transfer.forbidden',
} as const;

/** kasa.transfer altındaki metnin anahtarı. */
export function transferErrorKey(error: unknown) {
  if (error instanceof NetworkError) return 'transfer.network';
  const code = error instanceof ApiError ? error.code : undefined;
  return (code && KEYS[code as keyof typeof KEYS]) || 'transfer.failed';
}
