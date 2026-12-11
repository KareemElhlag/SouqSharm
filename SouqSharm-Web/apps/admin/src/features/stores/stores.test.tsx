import { ApiError, type Transport } from '@souqsharm/api-client';
import { createSessionStore } from '@souqsharm/auth';
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import { QueryClient } from '@tanstack/react-query';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Layout } from '../../app/layout';
import { AppProviders } from '../../app/providers';
import { StoresScreen } from './stores-screen';
import { filtersFromParams, paramsFromFilters, storeName } from './stores-api';

afterEach(cleanup);

function item(n: number, extra: Record<string, unknown> = {}) {
  return {
    id: `id-${n}`,
    number: `SS-${100000 + n}`,
    categoryId: 'c1',
    status: 'Active',
    name: { ar: `متجر ${n}`, en: `Store ${n}` },
    ownerUserId: null,
    hasPendingEdit: false,
    pendingMedia: 0,
    createdAtUtc: '2026-12-01T10:00:00Z',
    ...extra,
  };
}

function pageOf(items: unknown[], total = items.length, page = 1) {
  const pageSize = 20;
  const totalPages = total === 0 ? 0 : Math.ceil(total / pageSize);
  return {
    items,
    page,
    pageSize,
    totalCount: total,
    totalPages,
    hasPrevious: page > 1,
    hasNext: page < totalPages,
  };
}

type Options = {
  accountType?: 'staff' | 'merchant';
  permissions?: string[];
  stores?: (query: Record<string, unknown>) => unknown;
  url?: string;
};

function renderStores(options: Options = {}) {
  const { accountType = 'staff', permissions = ['stores.manage'] } = options;
  const calls: Record<string, unknown>[] = [];
  const get = vi.fn(
    (
      path: string,
      o?: { query?: Record<string, unknown>; schema?: { parse: (v: unknown) => unknown } },
    ) => {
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
      if (path === '/admin/me') {
        return Promise.resolve({
          id: '1',
          name: 'Nour',
          email: 'n@example.test',
          status: 'Active',
          permissions,
        });
      }
      // Shell extras (unread badge, create-store categories) are not the list call under test.
      if (path === '/notifications/unread-count') return Promise.resolve({ count: 0 });
      if (path === '/admin/store-categories') return Promise.resolve([]);
      calls.push(o?.query ?? {});
      const answer = options.stores ? options.stores(o?.query ?? {}) : pageOf([item(1), item(2)]);
      if (answer instanceof Error) return Promise.reject(answer);
      return Promise.resolve(o?.schema ? o.schema.parse(answer) : answer);
    },
  );
  const transport = {
    get,
    post: vi.fn(),
    request: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn(),
  } as unknown as Transport;
  const session = createSessionStore({ transport });
  const router = createMemoryRouter(
    [{ path: '/', element: <Layout />, children: [{ path: 'stores', element: <StoresScreen /> }] }],
    { initialEntries: [options.url ?? '/stores'] },
  );
  render(
    <AppProviders
      session={session}
      transport={transport}
      queryClient={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <RouterProvider router={router} />
    </AppProviders>,
  );
  return { router, calls, user: userEvent.setup() };
}

describe('stores list', () => {
  it('shows the stores with a status badge written out, not colour alone', async () => {
    renderStores({
      stores: () =>
        pageOf([item(1), item(2, { status: 'Suspended', hasPendingEdit: true, pendingMedia: 2 })]),
    });
    const table = await screen.findByRole('table');
    expect(within(table).getByText('SS-100001')).toBeInTheDocument();
    expect(within(table).getByText('Suspended')).toBeInTheDocument();
    expect(within(table).getByText('Edit waiting')).toBeInTheDocument();
    expect(within(table).getByText('2 media waiting')).toBeInTheDocument();
    expect(screen.getByText('Showing 1 to 2 of 2')).toBeInTheDocument();
  });

  it('keeps the filters in the address and asks the server with them', async () => {
    const { router, calls, user } = renderStores();
    await screen.findByRole('table');
    await user.type(screen.getByLabelText('Search by name'), 'Blue');
    await user.selectOptions(screen.getByLabelText('Status'), 'Active');
    await user.click(screen.getByRole('button', { name: 'Apply filters' }));
    await waitFor(() => expect(router.state.location.search).toBe('?status=Active&search=Blue'));
    await waitFor(() =>
      expect(calls.at(-1)).toMatchObject({
        status: 'Active',
        search: 'Blue',
        page: 1,
        pageSize: 20,
      }),
    );
  });

  it('opens straight from an address with filters and ignores invalid values', async () => {
    const { calls } = renderStores({ url: '/stores?status=Bogus&page=-3&search=x' });
    await screen.findByRole('table');
    expect(calls[0]).toMatchObject({ status: null, page: 1, search: 'x' });
  });

  it('says "no results" with a way back when filters match nothing, and "empty" when there are no stores', async () => {
    const filtered = renderStores({ url: '/stores?search=zzz', stores: () => pageOf([]) });
    expect(await screen.findByText('No results')).toBeInTheDocument();
    await filtered.user.click(screen.getByRole('button', { name: 'Clear filters' }));
    await waitFor(() => expect(filtered.router.state.location.search).toBe(''));
    cleanup();
    renderStores({ stores: () => pageOf([]) });
    expect(await screen.findByText('No stores yet')).toBeInTheDocument();
  });

  it('pages through the server and shows which page it is', async () => {
    const { router, user } = renderStores({
      stores: (q) => pageOf([item(Number(q['page']))], 45, Number(q['page'])),
    });
    expect(await screen.findByText('Page 1 of 3')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Previous page' })).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'Next page' }));
    await waitFor(() => expect(router.state.location.search).toBe('?page=2'));
    expect(await screen.findByText('Page 2 of 3')).toBeInTheDocument();
  });

  it('shows a failed load with a retry, not an empty list', async () => {
    renderStores({
      stores: () =>
        new ApiError({ kind: 'request', status: 500, message: 'Boom', traceId: 'trace-9' }),
    });
    expect(await screen.findByText(/Could not load stores/)).toBeInTheDocument();
    expect(screen.getByText(/trace-9/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
    expect(screen.queryByText('No stores yet')).not.toBeInTheDocument();
  });

  it('shows "denied" when the server refuses, and never calls the list without the permission', async () => {
    const denied = renderStores({ permissions: ['catalog.manage'] });
    expect(await screen.findByText('You do not have access to this')).toBeInTheDocument();
    expect(screen.getByText(/stores\.manage/)).toBeInTheDocument();
    expect(denied.calls).toHaveLength(0);
    cleanup();
    renderStores({ stores: () => new ApiError({ kind: 'forbidden', status: 403, message: 'no' }) });
    expect(await screen.findByText('You do not have access to this')).toBeInTheDocument();
  });

  it('keeps a merchant out and does not call the staff list', async () => {
    const merchant = renderStores({ accountType: 'merchant' });
    expect(await screen.findByText('This dashboard is not for your account')).toBeInTheDocument();
    expect(merchant.calls).toHaveLength(0);
  });
});

describe('store filters in the address', () => {
  it('round-trips and drops defaults', () => {
    const filters = filtersFromParams(
      new URLSearchParams('status=Closed&search=%20a%20&page=3&number=SS-100001'),
    );
    expect(filters).toEqual({ status: 'Closed', search: 'a', number: 'SS-100001', page: 3 });
    expect(paramsFromFilters(filters).toString()).toBe(
      'status=Closed&search=a&number=SS-100001&page=3',
    );
    expect(paramsFromFilters(filtersFromParams(new URLSearchParams())).toString()).toBe('');
  });

  it('cuts a search at the 100 characters the API accepts', () => {
    expect(filtersFromParams(new URLSearchParams(`search=${'x'.repeat(150)}`)).search).toHaveLength(
      100,
    );
  });

  it('picks the name in the active language, then Arabic, then English, then anything', () => {
    expect(storeName({ ar: 'أ', en: 'A' }, 'en')).toBe('A');
    expect(storeName({ ar: 'أ', en: 'A' }, 'ru')).toBe('أ');
    expect(storeName({ en: 'A' }, 'ru')).toBe('A');
    expect(storeName({ fr: 'F' }, 'ru')).toBe('F');
    expect(storeName(null, 'ar')).toBeNull();
    expect(storeName({ ar: '  ' }, 'ar')).toBeNull();
  });
});
