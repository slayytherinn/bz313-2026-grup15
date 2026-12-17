import { authHandlers } from './auth';
import { billHandlers } from './bills';
import { menuHandlers } from './menu';
import { orderHandlers } from './orders';
import { categoryHandlers } from './categories';
import { reportHandlers } from './reports';
import { staffHandlers } from './staff';
import { printJobHandlers } from './printJobs';
import { tableHandlers } from './tables';

export const handlers = [
  ...authHandlers,
  ...billHandlers,
  ...menuHandlers,
  ...orderHandlers,
  ...categoryHandlers,
  ...printJobHandlers,
  ...tableHandlers,
  ...staffHandlers,
  ...reportHandlers,
];
