import { apiRequest } from '../../shared/api/client';
import type { Order } from '../../shared/contract';

export interface OrderRequest {
  items: {
    productId: number;
    quantity: number;
    removedIngredientIds: number[];
  }[];
  customerNote: string;
}

export function sendOrder(
  body: OrderRequest,
  idempotencyKey: string
) {
  return apiRequest<Order>('/public/orders', {
    method: 'POST',
    body,
    idempotencyKey,
  });
}
