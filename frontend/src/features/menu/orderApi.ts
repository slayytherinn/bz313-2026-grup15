import { apiRequest } from '../../shared/api/client';

export interface OrderRequest {
  items: {
    productId: number;
    quantity: number;
    removedIngredientIds: number[];
  }[];
  customerNote: string;
}

export interface OrderResponse {
  id: number;
  tableNo: number;
  billId: number;
  status: 'PendingApproval' | 'Approved' |
    'Rejected' | 'Cancelled';
  total: number;
}

export function sendOrder(
  body: OrderRequest,
  idempotencyKey: string
) {
  return apiRequest<OrderResponse>('/public/orders', {
    method: 'POST',
    body,
    idempotencyKey,
  });
}