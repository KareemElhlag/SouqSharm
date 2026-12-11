import { describe, expect, it, vi } from 'vitest';
import { z } from 'zod';
import { ApiError, toDataError } from './errors';
import { createTransport, CSRF_HEADER } from './transport';

type Call = { url: string; method: string; headers: Headers; body: unknown };

function json(status: number, body?: unknown, headers?: Record<string, string>): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json', ...headers },
  });
}

function setup(
  responder: (call: Call, index: number) => Response | Promise<Response> | Error,
  extra: Partial<Parameters<typeof createTransport>[0]> = {},
) {
  const calls: Call[] = [];
  const fetchFake = vi.fn((url: string | URL | Request, init?: RequestInit) => {
    const call: Call = {
      url: typeof url === 'string' ? url : url instanceof URL ? url.href : url.url,
      method: init?.method ?? 'GET',
      headers: new Headers(init?.headers),
      body: init?.body ?? null,
    };
    calls.push(call);
    const outcome = responder(call, calls.length - 1);
    if (outcome instanceof Error) return Promise.reject(outcome);
    return Promise.resolve(outcome);
  });
  const onSessionLost = vi.fn();
  const transport = createTransport({
    baseUrl: '/api',
    fetch: fetchFake,
    readCookie: (name) => (name === '__Host-ss_csrf' ? 'csrf-value' : undefined),
    language: () => 'ar',
    onSessionLost,
    ...extra,
  });
  return { transport, calls, onSessionLost, fetchFake };
}

describe('transport requests', () => {
  it('sends GET without a CSRF header and with the language', async () => {
    const { transport, calls } = setup(() => json(200, { ok: true }));
    await transport.get('/identity/me', { query: { page: 2, skip: undefined } });
    expect(calls[0]?.url).toBe('/api/identity/me?page=2');
    expect(calls[0]?.headers.get(CSRF_HEADER)).toBeNull();
    expect(calls[0]?.headers.get('Accept-Language')).toBe('ar');
  });

  it('sends FormData as multipart: no JSON content type, CSRF still attached', async () => {
    const { transport, calls } = setup(() => json(201, { id: 'f1' }));
    const form = new FormData();
    form.set('purpose', 'store-media');
    form.set('file', new Blob(['x'], { type: 'image/png' }), 'a.png');
    await transport.post('/files', { body: form });
    expect(calls[0]?.body).toBe(form);
    expect(calls[0]?.headers.get('Content-Type')).toBeNull();
    expect(calls[0]?.headers.get(CSRF_HEADER)).toBe('csrf-value');
  });

  it.each(['POST', 'PUT', 'PATCH', 'DELETE'] as const)(
    'sends the CSRF header on %s',
    async (method) => {
      const { transport, calls } = setup(() => json(204));
      await transport.request(method, '/admin/stores/1/suspend');
      expect(calls[0]?.headers.get(CSRF_HEADER)).toBe('csrf-value');
    },
  );

  it('sends a JSON body and an idempotency key', async () => {
    const { transport, calls } = setup(() => json(201, { id: 'x' }));
    await transport.post('/checkout', { body: { cart: 1 }, idempotencyKey: 'key-1' });
    expect(calls[0]?.body).toBe('{"cart":1}');
    expect(calls[0]?.headers.get('Content-Type')).toBe('application/json');
    expect(calls[0]?.headers.get('Idempotency-Key')).toBe('key-1');
  });

  it('uses same-origin credentials and never puts a token in the URL or headers', async () => {
    const { transport, calls, fetchFake } = setup(() => json(200, {}));
    await transport.get('/identity/me');
    const init = fetchFake.mock.calls[0]?.[1];
    expect(init?.credentials).toBe('same-origin');
    expect(calls[0]?.headers.get('Authorization')).toBeNull();
    expect(calls[0]?.url).not.toMatch(/token/i);
  });

  it('returns undefined for 204 and validates other bodies with the schema', async () => {
    const ok = setup(() => json(200, { name: 'Blue' }));
    await expect(
      ok.transport.get('/x', { schema: z.object({ name: z.string() }) }),
    ).resolves.toEqual({ name: 'Blue' });
    const bad = setup(() => json(200, { name: 5 }));
    await expect(
      bad.transport.get('/x', { schema: z.object({ name: z.string() }) }),
    ).rejects.toMatchObject({ kind: 'request' });
    const none = setup(() => json(204));
    await expect(none.transport.post('/x')).resolves.toBeUndefined();
  });
});

describe('transport errors', () => {
  it('maps the API error body, including the trace id and field errors', async () => {
    const { transport } = setup(() =>
      json(422, {
        status: 422,
        code: 'VAL.Failed',
        title: 'Validation',
        message: 'Fix the marked fields.',
        traceId: 'trace-9',
        errors: [{ field: 'name', code: 'VAL.Required', message: 'Name is required.' }],
      }),
    );
    const error = await transport.post('/x', { body: {} }).catch((e: unknown) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({
      kind: 'validation',
      status: 422,
      traceId: 'trace-9',
      message: 'Fix the marked fields.',
    });
    expect((error as ApiError).fieldErrors).toEqual([
      { field: 'name', code: 'VAL.Required', message: 'Name is required.' },
    ]);
  });

  it('maps 403 to forbidden and falls back to the trace header', async () => {
    const { transport } = setup(() =>
      json(403, { code: 'GEN.Forbidden', message: 'No.' }, { 'X-Trace-Id': 'h-1' }),
    );
    await expect(transport.get('/admin/audit')).rejects.toMatchObject({
      kind: 'forbidden',
      traceId: 'h-1',
    });
  });

  it('maps an unreadable error body to a request failure that names the status', async () => {
    const { transport } = setup(() => new Response('<html>', { status: 502 }));
    const error = await transport.get('/x').catch((e: unknown) => e);
    expect(error).toMatchObject({ kind: 'request', status: 502 });
    expect((error as ApiError).message).toContain('502');
  });

  it('maps a network failure to offline and a timeout to timeout', async () => {
    const offline = setup(() => new TypeError('Failed to fetch'));
    await expect(offline.transport.get('/x')).rejects.toMatchObject({ kind: 'offline' });
    const slow = setup(() => new Error('never used'), {
      timeoutMs: 5,
      fetch: ((_url: string, init?: RequestInit) =>
        new Promise((_resolve, reject) => {
          init?.signal?.addEventListener('abort', () =>
            reject(new DOMException('aborted', 'AbortError')),
          );
        })) as unknown as typeof fetch,
    });
    await expect(slow.transport.get('/x')).rejects.toMatchObject({ kind: 'timeout' });
  });

  it('passes a caller cancellation through untouched', async () => {
    const controller = new AbortController();
    const { transport } = setup(() => {
      controller.abort();
      return new DOMException('aborted', 'AbortError');
    });
    await expect(transport.get('/x', { signal: controller.signal })).rejects.not.toBeInstanceOf(
      ApiError,
    );
  });

  it('hands failures to DataState in its own words', () => {
    expect(toDataError(new ApiError({ kind: 'forbidden', message: 'No', traceId: 't' }))).toEqual({
      kind: 'forbidden',
      message: 'No',
      traceId: 't',
    });
    expect(toDataError(new Error('boom'))).toEqual({ kind: 'request' });
  });
});

describe('transport session renewal', () => {
  it('refreshes once and retries the original request', async () => {
    const { transport, calls, onSessionLost } = setup((call, index) => {
      if (call.url === '/api/identity/auth/refresh') return json(200, { sessionId: 's' });
      return index === 0 ? json(401, { code: 'GEN.Unauthorized' }) : json(200, { ok: true });
    });
    await expect(transport.get('/identity/me')).resolves.toEqual({ ok: true });
    expect(calls.map((c) => `${c.method} ${c.url}`)).toEqual([
      'GET /api/identity/me',
      'POST /api/identity/auth/refresh',
      'GET /api/identity/me',
    ]);
    expect(calls[1]?.headers.get(CSRF_HEADER)).toBe('csrf-value');
    expect(onSessionLost).not.toHaveBeenCalled();
  });

  it('runs a single refresh for many parallel 401s', async () => {
    let refreshes = 0;
    const { transport } = setup((call) => {
      if (call.url === '/api/identity/auth/refresh') {
        refreshes += 1;
        return json(200, {});
      }
      return refreshes === 0 ? json(401, {}) : json(200, { ok: true });
    });
    await Promise.all([transport.get('/a'), transport.get('/b'), transport.get('/c')]);
    expect(refreshes).toBe(1);
  });

  it('reports the lost session once the refresh fails, and does not loop', async () => {
    const { transport, calls, onSessionLost } = setup((call) =>
      call.url === '/api/identity/auth/refresh'
        ? json(401, { code: 'SES.Invalid' })
        : json(401, {}),
    );
    await expect(transport.get('/identity/me')).rejects.toMatchObject({ kind: 'unauthorized' });
    expect(onSessionLost).toHaveBeenCalledTimes(1);
    expect(calls).toHaveLength(2);
  });

  it('reports the lost session when the retry is still 401', async () => {
    const { transport, calls, onSessionLost } = setup((call) =>
      call.url === '/api/identity/auth/refresh' ? json(200, {}) : json(401, {}),
    );
    await expect(transport.get('/identity/me')).rejects.toMatchObject({ kind: 'unauthorized' });
    expect(calls).toHaveLength(3);
    expect(onSessionLost).toHaveBeenCalledTimes(1);
  });

  it('retries once after a 409 refresh (another tab renewed the cookies)', async () => {
    const { transport } = setup((call, index) => {
      if (call.url === '/api/identity/auth/refresh')
        return json(409, { code: 'SES.RefreshTokenAlreadyUsed' });
      return index === 0 ? json(401, {}) : json(200, { ok: true });
    });
    await expect(transport.get('/identity/me')).resolves.toEqual({ ok: true });
  });

  it('does not try to renew a failed sign-in or the refresh call itself', async () => {
    const { transport, calls, onSessionLost } = setup(() =>
      json(401, { code: 'IDN.InvalidCredentials' }),
    );
    await expect(transport.post('/identity/auth/login', { body: {} })).rejects.toMatchObject({
      kind: 'unauthorized',
    });
    expect(calls).toHaveLength(1);
    expect(onSessionLost).not.toHaveBeenCalled();
  });
});
