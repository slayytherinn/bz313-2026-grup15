import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';
import '../shared/i18n/setup';
import '../app/translations';

afterEach(() => {
  cleanup();
});
