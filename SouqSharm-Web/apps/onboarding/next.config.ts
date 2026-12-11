import { readPublicConfig } from '@souqsharm/config';
import type { NextConfig } from 'next';

// A production build stops here if the API base is missing or points at localhost.
readPublicConfig({
  apiBase: process.env['NEXT_PUBLIC_API_BASE'],
  mode: process.env['NODE_ENV'],
});

const config: NextConfig = {
  // The shared packages are TypeScript source inside the workspace.
  transpilePackages: [
    '@souqsharm/ui',
    '@souqsharm/config',
    '@souqsharm/api-client',
    '@souqsharm/auth',
  ],
  poweredByHeader: false,
};

export default config;
