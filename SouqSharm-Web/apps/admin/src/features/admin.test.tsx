import type { Transport } from '@souqsharm/api-client';
import { createSessionStore } from '@souqsharm/auth';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import { QueryClient } from '@tanstack/react-query';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppProviders } from '../app/providers';
import { routes } from '../routes/router';
import { capabilityFlags, nextOrderStatuses, translationsPayload } from './shared/admin-api';

afterEach(cleanup);

const ALL = [
  'users.manage',
  'staff.manage',
  'catalog.manage',
  'stores.manage',
  'moderation',
  'stock.manage',
  'orders.manage',
  'settings.manage',
  'audit.read',
];

function pageOf(items: unknown[]) {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    totalPages: items.length === 0 ? 0 : 1,
    hasPrevious: false,
    hasNext: false,
  };
}

const storeDetails = {
  id: 'store-1',
  storeNumber: 'SS-100001',
  categoryId: 'cat-1',
  status: 'Active',
  capabilities: 1,
  currency: 'EGP',
  allows360Media: false,
  ownerUserId: 'owner-1',
  name: { ar: 'متجر', en: 'Store One' },
  description: { en: 'Desc' },
  pendingRevisionId: 'rev-1',
  statusHistory: [],
  media: [
    {
      id: 'media-1',
      fileKey: 'k1',
      kind: 'image',
      role: 'logo',
      sortOrder: 0,
      state: 'Pending',
      rejectionReason: null,
      url: null,
    },
  ],
  location: null,
  addressPublished: false,
  directContact: null,
};

const productDetails = {
  id: 'prod-1',
  storeId: 'store-1',
  categoryId: 'pcat-1',
  sourceLanguage: 'en',
  name: { en: 'Mask' },
  description: { en: 'Diving mask' },
  features: [],
  price: 100,
  currency: 'EGP',
  barcode: null,
  sku: 'SKU1',
  totalStock: 5,
  variants: [],
  extras: [],
  media: [],
  approvalState: 'Pending',
  rejectionReason: null,
  isArchived: false,
  version: 3,
};

const orderDetails = {
  id: 'order-1',
  number: 'ORD-1',
  checkoutId: 'co-1',
  storeId: 'store-1',
  storeNumber: 'SS-100001',
  customerId: 'cust-1',
  customerName: 'Mona',
  status: 'Requested',
  currency: 'EGP',
  subtotal: 100,
  discount: 0,
  total: 100,
  createdAtUtc: '2026-12-01T10:00:00Z',
  lines: [],
  history: [
    { from: null, to: 'Requested', note: null, actorId: 'cust-1', atUtc: '2026-12-01T10:00:00Z' },
  ],
};

const settings = {
  whatsAppNumber: {
    value: '+201000000000',
    source: 'database',
    updatedAtUtc: null,
    updatedBy: null,
  },
  orderMessageTemplates: {
    value: { en: 'Hi {name}: {orders}' },
    source: 'appsettings',
    updatedAtUtc: null,
    updatedBy: null,
  },
  bookingMessageTemplates: {
    value: { en: 'Hi {name}: {bookings}' },
    source: 'appsettings',
    updatedAtUtc: null,
    updatedBy: null,
  },
  languages: { value: ['ar', 'en'], source: 'appsettings', updatedAtUtc: null, updatedBy: null },
  supportedLanguages: ['ar', 'en', 'ru'],
};

type Call = { method: string; path: string; body?: unknown };

function renderAdmin(url: string, permissions: string[] = ALL) {
  const calls: Call[] = [];
  const get = vi.fn((path: string, o?: { schema?: { parse: (v: unknown) => unknown } }) => {
    const answer = (value: unknown) => Promise.resolve(o?.schema ? o.schema.parse(value) : value);
    switch (true) {
      case path === '/identity/me':
        return answer({
          account: {
            id: '1',
            accountType: 'staff',
            displayName: 'Nour',
            isVerified: true,
            preferredLanguage: 'en',
          },
          status: 'Active',
        });
      case path === '/admin/me':
        return answer({
          id: '1',
          name: 'Nour',
          email: 'n@example.test',
          status: 'Active',
          permissions,
        });
      case path === '/notifications/unread-count':
        return answer({ count: 1 });
      case path === '/admin/dashboard/summary':
        return answer({
          generatedAtUtc: '2026-12-11T10:00:00Z',
          stores: { pendingProfileEdits: 2, pendingMedia: 3, byStatus: { Active: 4 } },
          catalog: { pendingProducts: 5, pendingOffers: 6, pendingBookables: 7 },
          requests: { requestedOrders: 8, requestedBookings: 9 },
          registrations: { sinceUtc: '2026-12-04T10:00:00Z', individuals: 10, merchants: 11 },
        });
      case path === '/admin/dashboard/products-by-store':
        return answer(
          pageOf([
            {
              storeId: 'store-1',
              storeNumber: 'SS-100001',
              pending: 1,
              approved: 2,
              rejected: 0,
              archived: 0,
              total: 3,
            },
          ]),
        );
      case path === '/admin/stores/store-1':
        return answer(storeDetails);
      case path === '/admin/store-categories':
        return answer([
          {
            id: 'cat-1',
            slug: 'dive',
            name: { en: 'Diving' },
            allowsDirectContact: true,
            defaultCapabilities: 1,
          },
        ]);
      case path === '/admin/stores/review-queue':
        return answer([
          {
            storeId: 'store-1',
            storeNumber: 'SS-100001',
            kind: 'profile',
            itemId: 'rev-1',
            submittedAtUtc: '2026-12-01T10:00:00Z',
          },
        ]);
      case path === '/admin/products/prod-1':
        return answer(productDetails);
      case path === '/admin/products' || path === '/admin/products/pending':
        return answer(
          pageOf([
            {
              id: 'prod-1',
              storeId: 'store-1',
              name: 'Mask',
              price: 100,
              currency: 'EGP',
              totalStock: 5,
              approvalState: 'Pending',
              isArchived: false,
              submittedAtUtc: '2026-12-01T10:00:00Z',
              version: 3,
            },
          ]),
        );
      case path === '/admin/offers' || path === '/admin/offers/pending':
        return answer(
          pageOf([
            {
              id: 'offer-1',
              productId: 'prod-1',
              storeId: 'store-1',
              kind: 'Percent',
              value: 10,
              startsAtUtc: '2026-12-01T10:00:00Z',
              endsAtUtc: '2026-12-20T10:00:00Z',
              approvalState: 'Pending',
              rejectionReason: null,
              isCancelled: false,
              version: 2,
            },
          ]),
        );
      case path === '/admin/product-categories':
        return answer([
          { id: 'pcat-1', slug: 'gear', name: { en: 'Gear' }, isActive: true, children: [] },
        ]);
      case path === '/admin/order-requests/order-1':
        return answer(orderDetails);
      case path === '/admin/order-requests':
        return answer(
          pageOf([
            {
              id: 'order-1',
              number: 'ORD-1',
              storeId: 'store-1',
              storeNumber: 'SS-100001',
              customerId: 'cust-1',
              customerName: 'Mona',
              status: 'Requested',
              total: 100,
              currency: 'EGP',
              createdAtUtc: '2026-12-01T10:00:00Z',
            },
          ]),
        );
      case path === '/admin/users/user-1':
        return answer({
          id: 'user-1',
          accountType: 'individual',
          status: 'Active',
          displayName: 'Mona',
          email: 'm@example.test',
          phone: null,
          emailConfirmed: true,
          phoneConfirmed: false,
          createdAtUtc: '2026-12-01T10:00:00Z',
          lastLoginAtUtc: null,
          isVerified: false,
          preferredLanguage: 'ar',
          suspensionReason: null,
          suspendedBy: null,
          suspendedAtUtc: null,
          store: null,
          addresses: [],
        });
      case path === '/admin/users':
        return answer(
          pageOf([
            {
              id: 'user-1',
              accountType: 'individual',
              status: 'Active',
              displayName: 'Mona',
              email: 'm@example.test',
              phone: null,
              emailConfirmed: true,
              phoneConfirmed: false,
              createdAtUtc: '2026-12-01T10:00:00Z',
              lastLoginAtUtc: null,
            },
          ]),
        );
      case path === '/admin/staff':
        return answer([
          {
            id: 'staff-1',
            name: 'Sara',
            email: 's@example.test',
            status: 'Active',
            permissions: ['stores.manage'],
          },
        ]);
      case path === '/admin/reviews':
        return answer(
          pageOf([
            {
              id: 'revw-1',
              target: 'Store',
              targetId: 'store-1',
              customerId: 'cust-1',
              customerName: 'Mona',
              rating: 1,
              comment: 'Bad',
              createdAtUtc: '2026-12-01T10:00:00Z',
              editedAtUtc: null,
              isRemoved: false,
              removedReason: null,
              storeId: 'store-1',
            },
          ]),
        );
      case path === '/admin/settings':
        return answer(settings);
      case path === '/admin/audit':
        return answer(
          pageOf([
            {
              id: 'a1',
              occurredAtUtc: '2026-12-01T10:00:00Z',
              actorUserId: '1',
              actorType: 'Staff',
              action: 'identity.staff.terminated',
              entityType: 'StaffMember',
              entityId: 'staff-1',
              details: { reason: 'x' },
            },
          ]),
        );
      case path === '/notifications':
        return answer(
          pageOf([
            {
              id: 'n1',
              type: 'order',
              title: 'New order',
              body: 'ORD-1',
              data: null,
              createdAtUtc: '2026-12-01T10:00:00Z',
              readAtUtc: null,
            },
          ]),
        );
      case path === '/admin/merchants':
        return answer(pageOf([]));
      default:
        return answer(pageOf([]));
    }
  });
  const mutate = (method: string) =>
    vi.fn((path: string, o?: { body?: unknown; schema?: { parse: (v: unknown) => unknown } }) => {
      calls.push({ method, path, body: o?.body });
      const value = path.endsWith('/inventory-sync')
        ? { lines: 4, productsChanged: 2 }
        : path === '/admin/settings'
          ? settings
          : path === '/admin/staff'
            ? { userId: 'staff-2' }
            : path.endsWith('-categories')
              ? { id: 'new-cat' }
              : path === '/admin/stores'
                ? { storeId: 'store-2', storeNumber: 'SS-100002' }
                : undefined;
      return Promise.resolve(o?.schema && value !== undefined ? o.schema.parse(value) : value);
    });
  const transport = {
    get,
    post: mutate('POST'),
    put: mutate('PUT'),
    patch: mutate('PATCH'),
    delete: mutate('DELETE'),
    request: vi.fn(),
  } as unknown as Transport;
  const session = createSessionStore({ transport });
  const router = createMemoryRouter(routes, { initialEntries: [url] });
  render(
    <AppProviders
      session={session}
      transport={transport}
      queryClient={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <RouterProvider router={router} />
    </AppProviders>,
  );
  return { calls, user: userEvent.setup() };
}

describe('admin helpers', () => {
  it('mirrors the order flow rules', () => {
    expect(nextOrderStatuses('Requested')).toEqual([
      'Contacted',
      'Paid',
      'Shipped',
      'Delivered',
      'Cancelled',
    ]);
    expect(nextOrderStatuses('Shipped')).toEqual(['Delivered']);
    expect(nextOrderStatuses('OnHold')).toEqual([]);
    expect(nextOrderStatuses('Delivered')).toEqual([]);
  });

  it('decodes capability flags and drops empty translations', () => {
    expect(capabilityFlags(1 | 4)).toEqual(['products', 'activities']);
    expect(translationsPayload({ ar: ' أ ', en: '', ru: 'r' })).toEqual({ ar: 'أ', ru: 'r' });
  });
});

describe('admin dashboard', () => {
  it('shows summary sections and marks bookables deferred, with no bookable screen link', async () => {
    renderAdmin('/');
    expect(await screen.findByText('Products waiting')).toBeInTheDocument();
    expect(screen.getByText('Bookables waiting')).toBeInTheDocument();
    expect(screen.getAllByText('Deferred').length).toBeGreaterThan(0);
    expect(screen.queryByRole('link', { name: /bookable/i })).not.toBeInTheDocument();
    expect(await screen.findByText('SS-100001')).toBeInTheDocument();
  });

  it('hides navigation the staff member has no permission for', async () => {
    renderAdmin('/', ['stores.manage']);
    expect(await screen.findByRole('link', { name: 'Stores' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Orders' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Staff' })).not.toBeInTheDocument();
  });

  it('denies a screen without its permission instead of calling it', async () => {
    renderAdmin('/orders', ['stores.manage']);
    expect(await screen.findByText('You do not have access to this')).toBeInTheDocument();
    expect(screen.getByText(/orders\.manage/)).toBeInTheDocument();
  });
});

describe('store detail', () => {
  it('suspends with a required reason and approves waiting media', async () => {
    const { calls, user } = renderAdmin('/stores/store-1');
    expect(await screen.findByText(/does not return its texts/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Suspend store' }));
    const reason = await screen.findByLabelText(/Reason/);
    await user.type(reason, 'Fraud reports');
    await user.click(screen.getAllByRole('button', { name: 'Suspend store' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/stores/store-1/suspend',
        body: { reason: 'Fraud reports' },
      }),
    );
    await user.click(screen.getAllByRole('button', { name: 'Approve' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/stores/store-1/media/media-1/approve',
        body: undefined,
      }),
    );
  });
});

describe('catalog review', () => {
  it('approves a product with its version and translations', async () => {
    const { calls, user } = renderAdmin('/products/prod-1');
    await user.click(await screen.findByRole('button', { name: 'Approve' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/products/prod-1/approve',
        body: {
          version: 3,
          names: { en: 'Mask' },
          descriptions: { en: 'Diving mask' },
          features: [],
        },
      }),
    );
  });

  it('rejects an offer with version and reason', async () => {
    const { calls, user } = renderAdmin('/offers?state=Pending');
    await user.click(await screen.findByRole('button', { name: 'Reject' }));
    await user.type(await screen.findByLabelText(/Reason/), 'Too deep');
    await user.click(screen.getAllByRole('button', { name: 'Reject' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/offers/offer-1/reject',
        body: { version: 2, reason: 'Too deep' },
      }),
    );
  });
});

describe('orders, people, moderation, platform, notifications', () => {
  it('moves an order forward with a note', async () => {
    const { calls, user } = renderAdmin('/orders/order-1');
    await user.click(await screen.findByRole('button', { name: 'Contacted' }));
    await user.type(await screen.findByLabelText(/Note/), 'Called');
    await user.click(screen.getAllByRole('button', { name: 'Contacted' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/order-requests/order-1/status',
        body: { status: 'Contacted', note: 'Called' },
      }),
    );
  });

  it('suspends a user with a reason', async () => {
    const { calls, user } = renderAdmin('/users/user-1');
    await user.click(await screen.findByRole('button', { name: 'Suspend account' }));
    await user.type(await screen.findByLabelText(/Reason/), 'Abuse');
    await user.click(screen.getAllByRole('button', { name: 'Suspend account' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/admin/users/user-1/suspend',
        body: { reason: 'Abuse' },
      }),
    );
  });

  it('saves staff permissions', async () => {
    const { calls, user } = renderAdmin('/staff');
    await user.click(await screen.findByRole('button', { name: 'Save permissions' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/admin/staff/staff-1/permissions',
        body: { permissions: ['stores.manage'] },
      }),
    );
  });

  it('removes a review with a reason', async () => {
    const { calls, user } = renderAdmin('/reviews');
    await user.click(await screen.findByRole('button', { name: 'Remove review' }));
    await user.type(await screen.findByLabelText(/Reason/), 'Spam');
    await user.click(screen.getAllByRole('button', { name: 'Remove review' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'DELETE',
        path: '/admin/reviews/revw-1',
        body: { reason: 'Spam' },
      }),
    );
  });

  it('saves the WhatsApp number and keeps booking templates read-only', async () => {
    const { calls, user } = renderAdmin('/settings');
    expect(await screen.findByText(/Bookings are deferred/)).toBeInTheDocument();
    const input = screen.getByLabelText('WhatsApp number');
    await user.clear(input);
    await user.type(input, '+201111111111');
    await user.click(screen.getAllByRole('button', { name: 'Save' })[0]!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/admin/settings',
        body: { whatsAppNumber: '+201111111111' },
      }),
    );
  });

  it('renders the audit trail', async () => {
    renderAdmin('/audit');
    expect(await screen.findByText('identity.staff.terminated')).toBeInTheDocument();
  });

  it('marks notifications read', async () => {
    const { calls, user } = renderAdmin('/notifications');
    await user.click(await screen.findByRole('button', { name: 'Mark as read' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/notifications/n1/read',
        body: undefined,
      }),
    );
  });
});
