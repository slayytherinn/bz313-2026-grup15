import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { productHandlers } from './products';
import { reportHandlers } from './reports';
import { staffHandlers } from './staff';
import { printJobHandlers } from './printJobs';
import { tableHandlers } from './tables';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...productHandlers,
  ...printJobHandlers,
  ...tableHandlers,
  ...staffHandlers,
  ...reportHandlers,
];
