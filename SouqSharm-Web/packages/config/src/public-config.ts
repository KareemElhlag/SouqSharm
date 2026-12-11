/**
 * Public (browser-visible) settings. Everything read here is compiled into the bundle, so nothing secret
 * may be added. Server-only values (Next.js server code) are a separate reader, added when one exists.
 */
export type PublicConfig = {
  /** Same-origin path of the API, for example "/api". Never the Swagger address. */
  readonly apiBase: string;
  readonly mode: 'development' | 'production';
};

export type PublicConfigSource = {
  readonly apiBase: string | undefined;
  readonly mode: string | undefined;
};

const LOCAL_HOST = /^(https?:\/\/)?(localhost|127\.0\.0\.1|\[::1\])(:\d+)?(\/|$)/i;

export function readPublicConfig(source: PublicConfigSource): PublicConfig {
  const mode = source.mode === 'production' ? 'production' : 'development';
  const apiBase = source.apiBase?.trim();

  if (!apiBase) {
    if (mode === 'production') {
      throw new Error(
        'API base is not set. Set VITE_API_BASE (or NEXT_PUBLIC_API_BASE) to the same-origin API path, for example /api. A production build has no localhost fallback.',
      );
    }
    return { apiBase: '/api', mode };
  }

  if (mode === 'production' && LOCAL_HOST.test(apiBase)) {
    throw new Error(
      `API base "${apiBase}" points at localhost. A production build must use the real same-origin API path.`,
    );
  }
  if (mode === 'production' && !/^\/(?!\/)/.test(apiBase)) {
    throw new Error(
      `API base "${apiBase}" is not a same-origin path. A production build must use a path such as /api, never an absolute or protocol-relative URL (the CSRF header and credentials must not leave this origin).`,
    );
  }
  if (/swagger/i.test(apiBase)) {
    throw new Error(
      `API base "${apiBase}" is a Swagger address. Use the API path, for example /api.`,
    );
  }

  return { apiBase: apiBase.replace(/\/+$/, ''), mode };
}
