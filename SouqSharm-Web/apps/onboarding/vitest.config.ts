import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test-setup.ts'],
    // Form tests type whole credentials with user-event while the workspace runs packages in
    // parallel; the default 5s is a machine-load coin flip, not a behaviour signal.
    testTimeout: 20_000,
  },
});
