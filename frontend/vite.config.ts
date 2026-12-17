/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Ön yüz API'yi göreli adresle çağırır (/api, /hubs). Geliştirmede bu istekler
// arka uca yönlendirilir; arka uç CORS açmaz (docs/CONTRACT.md Bölüm 1).
const backend = 'http://localhost:5000';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: backend, changeOrigin: true },
      '/hubs': { target: backend, changeOrigin: true, ws: true },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    testTimeout: 20_000, // setup.ts'teki bekleme sınırından uzun olmalı
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
});
