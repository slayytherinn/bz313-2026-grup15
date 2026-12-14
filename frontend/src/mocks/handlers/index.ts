import { authHandlers } from './auth';
import { orderHandlers } from './orders';

export const handlers = [...authHandlers, ...orderHandlers];
