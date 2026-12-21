/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Geliştirmede API, SignalR ve ürün görselleri aynı kökenden arka uca yönlendirilir.
const backend = 'http://localhost:5000';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: backend, changeOrigin: true },
      '/images': { target: backend, changeOrigin: true },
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
