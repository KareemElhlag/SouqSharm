import { createAppRuntime } from '@souqsharm/auth';

/** The one transport and session store of this dashboard. */
export const runtime = createAppRuntime({
  apiBase: __API_BASE__,
  language: () => document.documentElement.lang || 'ar',
});
