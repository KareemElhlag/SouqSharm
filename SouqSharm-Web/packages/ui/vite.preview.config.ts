import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

// Development-only gallery of the UI states. Run: pnpm --filter @souqsharm/ui preview
export default defineConfig({
  root: 'preview',
  plugins: [react(), tailwindcss()],
  server: { port: 5199, strictPort: true },
});
