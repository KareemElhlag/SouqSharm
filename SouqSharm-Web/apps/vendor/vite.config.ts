/// <reference types="vitest/config" />
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { readPublicConfig } from '@souqsharm/config';
import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), 'VITE_');
  // A production build stops here if the API base is missing or points at localhost.
  const config = readPublicConfig({ apiBase: env['VITE_API_BASE'], mode });
  return {
    base: '/vendor/',
    plugins: [react(), tailwindcss()],
    define: { __API_BASE__: JSON.stringify(config.apiBase) },
    server: {
      port: 5174,
      // Development only: the dashboards call the API on their own origin. The one-origin proxy for the
      // browser tests (/, /admin, /vendor, /api on one HTTPS address) is a separate step.
      proxy: { '/api': { target: 'http://localhost:5080', changeOrigin: false } },
    },
    test: {
      environment: 'jsdom',
      globals: true,
      setupFiles: ['./src/test-setup.ts'],
    },
  };
});
