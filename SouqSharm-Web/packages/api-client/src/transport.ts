import type { ZodType } from 'zod';
import { ApiError, errorBodySchema, type ErrorBody, type FieldError } from './errors';

export const CSRF_COOKIE = '__Host-ss_csrf';
export const CSRF_HEADER = 'X-CSRF-Token';
export const TRACE_HEADER = 'X-Trace-Id';
const REFRESH_PATH = '/identity/auth/refresh';
const AUTH_PATH_PREFIX = '/identity/auth/';
const SAFE_METHODS = new Set(['GET', 'HEAD', 'OPTIONS']);

export type HttpMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';

export type TransportOptions = {
  /** Same-origin API path such as "/api". Comes from packages/config, never from Swagger. */
  readonly baseUrl: string;
  readonly fetch?: typeof globalThis.fetch;
  /** Reads a cookie by name. The default reads document.cookie in the browser. */
  readonly readCookie?: (name: string) => string | undefined;
  /** The active UI language, sent as Accept-Language so server messages arrive translated. */
  readonly language?: () => string;
  readonly timeoutMs?: number;
  /** Called once when the session cannot be renewed: the app shows the sign-in step. */
  readonly onSessionLost?: () => void;
};

export type RequestOptions<T> = {
  readonly query?: Readonly<Record<string, string | number | boolean | null | undefined>>;
  /** A JSON value, or FormData for the multipart endpoints (file upload, stock CSV import). */
  readonly body?: unknown;
  /** Required by the API for checkout and booking creation. The caller makes it once per user intent. */
  readonly idempotencyKey?: string;
  readonly signal?: AbortSignal;
  /** Validates the response at the boundary. Types do not survive the network. */
  readonly schema?: ZodType<T>;
};

export type Transport = {
  readonly request: <T = void>(
    method: HttpMethod,
    path: string,
    options?: RequestOptions<T>,
  ) => Promise<T>;
  readonly get: <T>(path: string, options?: RequestOptions<T>) => Promise<T>;
  readonly post: <T = void>(path: string, options?: RequestOptions<T>) => Promise<T>;
  readonly put: <T = void>(path: string, options?: RequestOptions<T>) => Promise<T>;
  readonly patch: <T = void>(path: string, options?: RequestOptions<T>) => Promise<T>;
  readonly delete: <T = void>(path: string, options?: RequestOptions<T>) => Promise<T>;
};

function browserCookie(name: string): string | undefined {
  if (typeof document === 'undefined') return undefined;
  for (const part of document.cookie.split('; ')) {
    const index = part.indexOf('=');
    if (index > 0 && part.slice(0, index) === name) {
      try {
        return decodeURIComponent(part.slice(index + 1));
      } catch {
        return undefined; // a malformed cookie value must not crash every request
      }
    }
  }
  return undefined;
}

function buildUrl(baseUrl: string, path: string, query: RequestOptions<unknown>['query']): string {
  const base = baseUrl.replace(/\/+$/, '');
  const suffix = path.startsWith('/') ? path : `/${path}`;
  if (!query) return `${base}${suffix}`;
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== null) params.set(key, String(value));
  }
  const text = params.toString();
  return text ? `${base}${suffix}?${text}` : `${base}${suffix}`;
}

async function readErrorBody(response: Response): Promise<ErrorBody | undefined> {
  try {
    const parsed = errorBodySchema.safeParse(await response.json());
    return parsed.success ? parsed.data : undefined;
  } catch {
    return undefined;
  }
}

export function createTransport(options: TransportOptions): Transport {
  const doFetch = options.fetch ?? globalThis.fetch.bind(globalThis);
  const readCookie = options.readCookie ?? browserCookie;
  const timeoutMs = options.timeoutMs ?? 30_000;
  let refreshInFlight: Promise<boolean> | null = null;

  function headersFor(
    method: HttpMethod,
    init: { hasBody: boolean; isFormData?: boolean; idempotencyKey?: string | undefined },
  ): Headers {
    const headers = new Headers({ Accept: 'application/json' });
    const language = options.language?.();
    if (language) headers.set('Accept-Language', language);
    // FormData carries its own multipart boundary: the browser must set that header itself.
    if (init.hasBody && !init.isFormData) headers.set('Content-Type', 'application/json');
    if (init.idempotencyKey) headers.set('Idempotency-Key', init.idempotencyKey);
    if (!SAFE_METHODS.has(method)) {
      const csrf = readCookie(CSRF_COOKIE);
      if (csrf) headers.set(CSRF_HEADER, csrf);
    }
    return headers;
  }

  async function send(
    method: HttpMethod,
    url: string,
    init: { body?: unknown; idempotencyKey?: string | undefined; signal?: AbortSignal | undefined },
  ): Promise<Response> {
    const timeout = AbortSignal.timeout(timeoutMs);
    const signal = init.signal ? AbortSignal.any([init.signal, timeout]) : timeout;
    const hasBody = init.body !== undefined;
    const isFormData = typeof FormData !== 'undefined' && init.body instanceof FormData;
    try {
      return await doFetch(url, {
        method,
        headers: headersFor(method, { hasBody, isFormData, idempotencyKey: init.idempotencyKey }),
        body: hasBody ? (isFormData ? (init.body as FormData) : JSON.stringify(init.body)) : null,
        credentials: 'same-origin',
        signal,
      });
    } catch (cause) {
      // The caller cancelled (a stale query): not a failure, pass it on untouched.
      if (init.signal?.aborted) throw cause;
      if (timeout.aborted) {
        throw new ApiError({
          kind: 'timeout',
          message: 'The server took too long to answer.',
          cause,
        });
      }
      throw new ApiError({ kind: 'offline', message: 'The server could not be reached.', cause });
    }
  }

  /** One refresh at a time, however many requests got a 401 together. */
  function refreshSession(): Promise<boolean> {
    refreshInFlight ??= (async () => {
      try {
        const response = await send('POST', buildUrl(options.baseUrl, REFRESH_PATH, undefined), {
          body: {},
        });
        // 409 means another tab already used this refresh token and the cookies are new: one retry is still worth it.
        return response.ok || response.status === 409;
      } catch {
        return false;
      }
    })().finally(() => {
      refreshInFlight = null;
    });
    return refreshInFlight;
  }

  async function failureFrom(response: Response): Promise<ApiError> {
    const body = await readErrorBody(response);
    const fieldErrors: FieldError[] = (body?.errors ?? []).map((item) => ({
      field: item.field ?? null,
      code: item.code,
      message: item.message,
    }));
    const kind =
      response.status === 401
        ? 'unauthorized'
        : response.status === 403
          ? 'forbidden'
          : fieldErrors.length > 0
            ? 'validation'
            : 'request';
    return new ApiError({
      kind,
      status: response.status,
      code: body?.code,
      traceId: body?.traceId ?? response.headers.get(TRACE_HEADER) ?? undefined,
      message:
        body?.message ??
        body?.title ??
        `The request failed with status ${String(response.status)}.`,
      fieldErrors,
    });
  }

  async function request<T = void>(
    method: HttpMethod,
    path: string,
    opts: RequestOptions<T> = {},
  ): Promise<T> {
    const url = buildUrl(options.baseUrl, path, opts.query);
    const attempt = () =>
      send(method, url, {
        body: opts.body,
        idempotencyKey: opts.idempotencyKey,
        signal: opts.signal,
      });

    let response = await attempt();

    const canRenew = response.status === 401 && !path.startsWith(AUTH_PATH_PREFIX);
    if (canRenew) {
      const renewed = await refreshSession();
      if (renewed) response = await attempt();
      if (!renewed || response.status === 401) {
        options.onSessionLost?.();
        throw await failureFrom(response);
      }
    }

    if (!response.ok) throw await failureFrom(response);
    if (response.status === 204) return undefined as T;

    let json: unknown;
    try {
      json = await response.json();
    } catch (cause) {
      throw new ApiError({
        kind: 'request',
        status: response.status,
        message: 'The server answered with data this app does not understand.',
        traceId: response.headers.get(TRACE_HEADER) ?? undefined,
        cause,
      });
    }
    if (!opts.schema) return json as T;
    const checked = opts.schema.safeParse(json);
    if (!checked.success) {
      throw new ApiError({
        kind: 'request',
        status: response.status,
        message: 'The server answered with data this app does not understand.',
        traceId: response.headers.get(TRACE_HEADER) ?? undefined,
        cause: checked.error,
      });
    }
    return checked.data;
  }

  return {
    request,
    get: (path, o) => request('GET', path, o),
    post: (path, o) => request('POST', path, o),
    put: (path, o) => request('PUT', path, o),
    patch: (path, o) => request('PATCH', path, o),
    delete: (path, o) => request('DELETE', path, o),
  };
}
