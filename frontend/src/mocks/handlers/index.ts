import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { staffHandlers } from './staff';
import { tableHandlers } from './tables';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...tableHandlers,
  ...staffHandlers,
];
