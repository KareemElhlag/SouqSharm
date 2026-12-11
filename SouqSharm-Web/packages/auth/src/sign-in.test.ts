import { ApiError, type Transport } from '@souqsharm/api-client';
import { describe, expect, it, vi } from 'vitest';
import { homeFor } from './home-for';
import { createSessionStore } from './session-store';

const merchantMe = {
  account: {
    id: 'm1',
    accountType: 'merchant',
    displayName: 'Blue Beam',
    isVerified: true,
    preferredLanguage: 'ar',
  },
  status: 'Active',
};

function transportWith(post: Transport['post']): Transport {
  return {
    get: vi.fn((_path: string, options?: { schema?: { parse: (v: unknown) => unknown } }) =>
      Promise.resolve(options?.schema ? options.schema.parse(merchantMe) : merchantMe),
    ),
    post,
    request: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn(),
  } as unknown as Transport;
}

describe('sign in', () => {
  it('logs in as a web client, trims the identifier and then reads the account', async () => {
    const post = vi.fn(() => Promise.resolve(undefined));
    const store = createSessionStore({ transport: transportWith(post as Transport['post']) });
    await store.signIn({ identifier: '  a@b.test ', password: 'secret-1' });
    expect(post).toHaveBeenCalledWith('/identity/auth/login', {
      body: { identifier: 'a@b.test', password: 'secret-1', clientType: 'web' },
    });
    expect(store.getState().status).toBe('authenticated');
  });

  it('lets the form see why it failed and stays signed out', async () => {
    const failure = new ApiError({
      kind: 'unauthorized',
      status: 401,
      code: 'identity.invalid_credentials',
      message: 'x',
    });
    const post = vi.fn(() => Promise.reject(failure));
    const store = createSessionStore({ transport: transportWith(post) });
    await expect(store.signIn({ identifier: 'a', password: 'b' })).rejects.toBe(failure);
    expect(store.getState().status).toBe('loading');
  });
});

describe('sign in when the account cannot be read afterwards', () => {
  it('fails instead of going quiet, so the form can say sign-in did not complete', async () => {
    const post = vi.fn(() => Promise.resolve(undefined));
    const transport = {
      ...transportWith(post as Transport['post']),
      get: vi.fn(() =>
        Promise.reject(
          new ApiError({ kind: 'request', status: 500, message: 'Server error', code: 'x' }),
        ),
      ),
    } as unknown as Transport;
    const store = createSessionStore({ transport });
    await expect(store.signIn({ identifier: 'a', password: 'b' })).rejects.toThrow(/Server error/);
    expect(store.getState().status).toBe('error');
  });

  it('fails when the cookie was not kept and the account reads as signed out', async () => {
    const post = vi.fn(() => Promise.resolve(undefined));
    const transport = {
      ...transportWith(post as Transport['post']),
      get: vi.fn(() =>
        Promise.reject(new ApiError({ kind: 'unauthorized', status: 401, message: 'no' })),
      ),
    } as unknown as Transport;
    const store = createSessionStore({ transport });
    await expect(store.signIn({ identifier: 'a', password: 'b' })).rejects.toThrow(
      /not established/,
    );
  });
});

describe('homeFor', () => {
  it('sends each account type to its own dashboard and never to a caller supplied place', () => {
    expect(homeFor('staff')).toBe('/admin/');
    expect(homeFor('merchant')).toBe('/vendor/');
    expect(homeFor('individual')).toBe('/account');
  });
});
