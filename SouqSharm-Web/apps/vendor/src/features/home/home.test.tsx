import { createSessionStore } from '@souqsharm/auth';
import type { Transport } from '@souqsharm/api-client';
import { render, screen, waitFor } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { describe, expect, it, vi } from 'vitest';
import { AppProviders } from '../../app/providers';
import { Layout } from '../../app/layout';
import { Home } from './home';

function transportFor(accountType: 'staff' | 'merchant' | null): Transport {
  const get = vi.fn((path: string) => {
    if (accountType === null)
      return Promise.reject(Object.assign(new Error('x'), { kind: 'unauthorized' }));
    if (path === '/identity/me') {
      return Promise.resolve({
        account: {
          id: '1',
          accountType,
          displayName: 'Nour',
          isVerified: true,
          preferredLanguage: 'en',
        },
        status: 'Active',
      });
    }
    return Promise.resolve({
      id: '1',
      name: 'Nour',
      email: 'n@example.test',
      status: 'Active',
      permissions: [],
    });
  });
  return {
    get,
    post: vi.fn(),
    request: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn(),
  } as unknown as Transport;
}

function renderApp(accountType: 'staff' | 'merchant') {
  const session = createSessionStore({ transport: transportFor(accountType) });
  const router = createMemoryRouter([
    { path: '/', element: <Layout />, children: [{ index: true, element: <Home /> }] },
  ]);
  return render(
    <AppProviders session={session}>
      <RouterProvider router={router} />
    </AppProviders>,
  );
}

describe('vendor home', () => {
  it('shows the shell and the next-phase note to the right account type', async () => {
    renderApp('merchant');
    await waitFor(() =>
      expect(
        screen.getByRole('heading', { name: /next phase|المرحلة التالية/ }),
      ).toBeInTheDocument(),
    );
    expect(screen.getByRole('link', { name: /skip to content|تخطَّ/i })).toBeInTheDocument();
    expect(screen.getByRole('main')).toBeInTheDocument();
  });

  it('tells the other account type this dashboard is not for it', async () => {
    renderApp('staff');
    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument());
    expect(
      screen.queryByRole('heading', { name: /next phase|المرحلة التالية/ }),
    ).not.toBeInTheDocument();
  });
});
