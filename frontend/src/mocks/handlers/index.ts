import { authHandlers } from './auth';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';

export const handlers = [
  ...authHandlers,
  ...menuHandlers,
  ...orderHandlers,
];
