import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { productHandlers } from './products';
import { categoryHandlers } from './categories';
import { reportHandlers } from './reports';
import { staffHandlers } from './staff';
import { printJobHandlers } from './printJobs';
import { tableHandlers } from './tables';
import { waiterCallHandlers } from './waiterCalls';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...productHandlers,
  ...categoryHandlers,
  ...printJobHandlers,
  ...tableHandlers,
  ...waiterCallHandlers,
  ...staffHandlers,
  ...reportHandlers,
];
