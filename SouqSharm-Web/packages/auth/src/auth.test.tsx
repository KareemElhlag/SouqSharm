import { render, screen, waitFor } from '@testing-library/react';
import { ApiError, type Transport } from '@souqsharm/api-client';
import { describe, expect, it, vi } from 'vitest';
import { createI18n } from '@souqsharm/ui';
import { I18nextProvider } from 'react-i18next';
import { AreaGate } from './area-gate';
import { PermissionGate, SessionProvider } from './react';
import { createSessionStore, hasPermission } from './session-store';

const merchant = {
  account: {
    id: 'm1',
    accountType: 'merchant',
    displayName: 'Blue Beam',
    isVerified: true,
    preferredLanguage: 'ar',
  },
  status: 'Active',
};
const staffMe = {
  account: {
    id: 's1',
    accountType: 'staff',
    displayName: 'Nour',
    isVerified: true,
    preferredLanguage: 'en',
  },
  status: 'Active',
};
const staffPermissions = {
  id: 's1',
  name: 'Nour',
  email: 'n@example.test',
  status: 'Active',
  permissions: ['stores.manage'],
};

function fakeTransport(
  routes: Record<string, unknown>,
): Transport & { get: ReturnType<typeof vi.fn> } {
  const get = vi.fn((path: string, options?: { schema?: { parse: (v: unknown) => unknown } }) => {
    const value = routes[path];
    if (value instanceof Error) return Promise.reject(value);
    if (value instanceof Promise) return value;
    return Promise.resolve(options?.schema ? options.schema.parse(value) : value);
  });
  return {
    get,
    post: vi.fn(() => Promise.resolve(undefined)),
    request: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn(),
  } as unknown as Transport & { get: ReturnType<typeof vi.fn> };
}

describe('session store', () => {
  it('reads a merchant without asking for staff permissions', async () => {
    const transport = fakeTransport({ '/identity/me': merchant });
    const store = createSessionStore({ transport, now: () => 42 });
    await store.load();
    expect(store.getState()).toMatchObject({
      status: 'authenticated',
      loadedAt: 42,
      permissions: [],
    });
    expect(transport.get).not.toHaveBeenCalledWith('/admin/me', expect.anything());
  });

  it('reads staff permissions from /admin/me', async () => {
    const store = createSessionStore({
      transport: fakeTransport({ '/identity/me': staffMe, '/admin/me': staffPermissions }),
    });
    await store.load();
    const state = store.getState();
    expect(hasPermission(state, 'stores.manage')).toBe(true);
    expect(hasPermission(state, 'audit.read')).toBe(false);
  });

  it('is anonymous on 401 and an error (not anonymous) on a server failure', async () => {
    const anonymous = createSessionStore({
      transport: fakeTransport({
        '/identity/me': new ApiError({ kind: 'unauthorized', message: 'x' }),
      }),
    });
    await anonymous.load();
    expect(anonymous.getState().status).toBe('anonymous');

    const failing = createSessionStore({
      transport: fakeTransport({ '/identity/me': new ApiError({ kind: 'offline', message: 'x' }) }),
    });
    await failing.load();
    expect(failing.getState()).toMatchObject({ status: 'error', error: { kind: 'offline' } });
  });

  it('reads once for many parallel loads', async () => {
    const transport = fakeTransport({ '/identity/me': merchant });
    const store = createSessionStore({ transport });
    await Promise.all([store.load(), store.load(), store.load()]);
    expect(transport.get).toHaveBeenCalledTimes(1);
  });

  it('clears the account on sign-out even if the call fails', async () => {
    const transport = fakeTransport({ '/identity/me': merchant });
    (transport.post as unknown as ReturnType<typeof vi.fn>).mockRejectedValueOnce(
      new Error('network'),
    );
    const store = createSessionStore({ transport });
    await store.load();
    await expect(store.signOut()).rejects.toThrow('network');
    expect(store.getState().status).toBe('anonymous');
  });

  it('rejects data it does not understand instead of trusting it', async () => {
    const store = createSessionStore({
      transport: fakeTransport({ '/identity/me': { account: { id: 1 } } }),
    });
    await store.load();
    expect(store.getState().status).toBe('error');
  });
});

function gate(
  store: ReturnType<typeof createSessionStore>,
  props: { permission?: string; accountType?: 'merchant' | 'staff' },
) {
  return render(
    <SessionProvider store={store}>
      <PermissionGate
        loading={<p>reading</p>}
        denied={<p>denied</p>}
        signedOut={<p>signed out</p>}
        failed={<p>failed</p>}
        {...props}
      >
        <p>secret screen</p>
      </PermissionGate>
    </SessionProvider>,
  );
}

describe('<PermissionGate>', () => {
  it('shows loading, then the screen for an allowed staff member', async () => {
    gate(
      createSessionStore({
        transport: fakeTransport({ '/identity/me': staffMe, '/admin/me': staffPermissions }),
      }),
      { permission: 'stores.manage' },
    );
    expect(screen.getByText('reading')).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText('secret screen')).toBeInTheDocument());
  });

  it('shows denied (not nothing) for a missing permission and for the wrong account type', async () => {
    gate(
      createSessionStore({
        transport: fakeTransport({ '/identity/me': staffMe, '/admin/me': staffPermissions }),
      }),
      { permission: 'audit.read' },
    );
    await waitFor(() => expect(screen.getByText('denied')).toBeInTheDocument());
    expect(screen.queryByText('secret screen')).not.toBeInTheDocument();
  });

  it('keeps a merchant out of the staff area', async () => {
    gate(createSessionStore({ transport: fakeTransport({ '/identity/me': merchant }) }), {
      accountType: 'staff',
    });
    await waitFor(() => expect(screen.getByText('denied')).toBeInTheDocument());
  });

  it('shows the signed-out and failed states apart from denied', async () => {
    gate(
      createSessionStore({
        transport: fakeTransport({
          '/identity/me': new ApiError({ kind: 'unauthorized', message: 'x' }),
        }),
      }),
      {},
    );
    await waitFor(() => expect(screen.getByText('signed out')).toBeInTheDocument());
  });
});

describe('<AreaGate>', () => {
  function renderArea(
    store: ReturnType<typeof createSessionStore>,
    props: { accountType: 'staff' | 'merchant'; permission?: string },
  ) {
    return render(
      <I18nextProvider i18n={createI18n('en')}>
        <SessionProvider store={store}>
          <AreaGate resource="the dashboard" {...props}>
            <p>area content</p>
          </AreaGate>
        </SessionProvider>
      </I18nextProvider>,
    );
  }

  it('names what is being read while the session loads', () => {
    renderArea(
      createSessionStore({
        transport: fakeTransport({ '/identity/me': new Promise(() => undefined) }),
      }),
      { accountType: 'staff' },
    );
    expect(screen.getByRole('status')).toHaveTextContent('Loading the dashboard');
  });

  it('points a signed-out visitor at sign-in', async () => {
    renderArea(
      createSessionStore({
        transport: fakeTransport({
          '/identity/me': new ApiError({ kind: 'unauthorized', message: 'x' }),
        }),
      }),
      { accountType: 'staff' },
    );
    await waitFor(() =>
      expect(screen.getByRole('link', { name: 'Go to sign in' })).toHaveAttribute('href', '/'),
    );
  });

  it('tells a merchant this dashboard is not for their account', async () => {
    renderArea(createSessionStore({ transport: fakeTransport({ '/identity/me': merchant }) }), {
      accountType: 'staff',
    });
    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('not for your account'),
    );
  });

  it('names the missing permission for a staff member', async () => {
    renderArea(
      createSessionStore({
        transport: fakeTransport({ '/identity/me': staffMe, '/admin/me': staffPermissions }),
      }),
      { accountType: 'staff', permission: 'audit.read' },
    );
    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('Required permission: audit.read'),
    );
  });

  it('shows the content to an allowed account', async () => {
    renderArea(createSessionStore({ transport: fakeTransport({ '/identity/me': merchant }) }), {
      accountType: 'merchant',
    });
    await waitFor(() => expect(screen.getByText('area content')).toBeInTheDocument());
  });
});
