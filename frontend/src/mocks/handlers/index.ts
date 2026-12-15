import { authHandlers } from './auth';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { categoryHandlers } from './categories';

export const handlers = [
  ...authHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...categoryHandlers,
];