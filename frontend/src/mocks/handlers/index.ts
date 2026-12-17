import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { productHandlers } from './products';
import { tableHandlers } from './tables';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...productHandlers,
  ...tableHandlers,
];
