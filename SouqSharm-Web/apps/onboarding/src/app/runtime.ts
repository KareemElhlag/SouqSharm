import { createAppRuntime } from '@souqsharm/auth';
import { readPublicConfig } from '@souqsharm/config';

const config = readPublicConfig({
  apiBase: process.env['NEXT_PUBLIC_API_BASE'],
  mode: process.env['NODE_ENV'],
});

/**
 * The one transport and session store of the sign-in app. Creating it makes no request: the session is read
 * by <SessionProvider> in the browser, so server rendering never calls the API.
 */
export const runtime = createAppRuntime({
  apiBase: config.apiBase,
  language: () => (typeof document === 'undefined' ? 'ar' : document.documentElement.lang || 'ar'),
});
