import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { categoryHandlers } from './categories';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...categoryHandlers,
];
