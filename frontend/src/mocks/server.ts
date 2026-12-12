// Testlerde aynı sahte API Node üzerinde çalışır.
import { setupServer } from 'msw/node';
import { handlers } from './handlers';

export const server = setupServer(...handlers);
