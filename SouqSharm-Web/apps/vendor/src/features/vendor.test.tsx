import type { Transport } from '@souqsharm/api-client';
import { createSessionStore } from '@souqsharm/auth';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import { QueryClient } from '@tanstack/react-query';
import userEvent from '@testing-library/user-event';
import { createMemoryRouter, RouterProvider } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { AppProviders } from '../app/providers';
import { routes } from '../routes/router';
import { flattenCategories } from './products/products-screen';
import {
  capabilityFlags,
  featuresFromText,
  parseInteger,
  toLocalInput,
  toUtcIso,
} from './shared/vendor-api';

afterEach(cleanup);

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
  name: { en: 'Store One' },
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
      state: 'Rejected',
      rejectionReason: 'Blurry logo',
      url: null,
    },
  ],
  location: { latitude: 27.9, longitude: 34.3, address: 'Naama Bay' },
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
  features: [{ en: 'Tempered glass' }],
  price: 100,
  currency: 'EGP',
  barcode: null,
  sku: 'SKU1',
  totalStock: 5,
  variants: [{ id: 'var-1', color: 'Blue', size: null, sku: 'SKU1-B', stock: 5 }],
  extras: [{ id: 'extra-1', name: { en: 'Gift wrap' }, price: 20, isAvailable: true }],
  media: [{ fileKey: 'pk1', kind: 'image', sortOrder: 0, url: null }],
  approvalState: 'Rejected',
  rejectionReason: 'Photo is unclear',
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
  lines: [
    {
      productId: 'prod-1',
      variantId: null,
      name: { en: 'Mask' },
      variantLabel: null,
      extras: [],
      unitPrice: 100,
      unitDiscount: 0,
      extrasUnitPrice: 0,
      quantity: 1,
      total: 100,
    },
  ],
  history: [
    { from: null, to: 'Requested', note: null, actorId: 'cust-1', atUtc: '2026-12-01T10:00:00Z' },
  ],
};

type Call = { method: string; path: string; body: unknown };

function renderVendor(url: string, accountType: 'merchant' | 'staff' = 'merchant', linked = true) {
  const calls: Call[] = [];
  const get = vi.fn((path: string, o?: { schema?: { parse: (v: unknown) => unknown } }) => {
    const answer = (value: unknown) => Promise.resolve(o?.schema ? o.schema.parse(value) : value);
    switch (true) {
      case path === '/identity/me':
        return answer({
          account: {
            id: 'owner-1',
            accountType,
            displayName: 'Nour',
            isVerified: true,
            preferredLanguage: 'en',
          },
          status: 'Active',
        });
      case path === '/notifications/unread-count':
        return answer({ count: 1 });
      case path === '/merchant/dashboard/summary':
        return answer(
          linked
            ? {
                generatedAtUtc: '2026-12-11T10:00:00Z',
                linked: true,
                store: {
                  id: 'store-1',
                  number: 'SS-100001',
                  status: 'Active',
                  hasPendingProfileEdit: true,
                  pendingMedia: 2,
                },
                products: {
                  byState: { Pending: 1, Approved: 4, Rejected: 1, Archived: 0 },
                  outOfStock: 1,
                  pendingOffers: 1,
                },
                bookables: { byState: {}, outOfStock: null, pendingOffers: null },
                requests: { requestedOrders: 3, requestedBookings: 0 },
                reviews: { sinceUtc: '2026-12-04T10:00:00Z', new: 2, total: 9 },
              }
            : {
                generatedAtUtc: '2026-12-11T10:00:00Z',
                linked: false,
                store: null,
                products: null,
                bookables: null,
                requests: null,
                reviews: null,
              },
        );
      case path === '/merchant/store':
        return answer(storeDetails);
      case path === '/merchant/products/prod-1':
        return answer(productDetails);
      case path === '/merchant/products/prod-1/stock-movements':
        return answer(
          pageOf([
            {
              variantId: null,
              delta: 5,
              quantityAfter: 5,
              source: 'Manual',
              reference: null,
              actorId: 'owner-1',
              atUtc: '2026-12-01T10:00:00Z',
            },
          ]),
        );
      case path === '/merchant/products':
        return answer(
          pageOf([
            {
              id: 'prod-1',
              storeId: 'store-1',
              name: 'Mask',
              price: 100,
              currency: 'EGP',
              totalStock: 5,
              approvalState: 'Rejected',
              isArchived: false,
              submittedAtUtc: '2026-12-01T10:00:00Z',
              version: 3,
            },
          ]),
        );
      case path === '/product-categories':
        return answer([
          {
            id: 'pcat-1',
            slug: 'gear',
            name: { en: 'Gear' },
            isActive: true,
            children: [
              { id: 'pcat-2', slug: 'masks', name: { en: 'Masks' }, isActive: true, children: [] },
            ],
          },
        ]);
      case path === '/merchant/offers':
        return answer(
          pageOf([
            {
              id: 'offer-1',
              productId: 'prod-1',
              storeId: 'store-1',
              kind: 'percent',
              value: 10,
              startsAtUtc: '2026-12-01T10:00:00Z',
              endsAtUtc: '2026-12-20T10:00:00Z',
              approvalState: 'Rejected',
              rejectionReason: 'Period overlaps a sale',
              isCancelled: false,
              version: 2,
            },
          ]),
        );
      case path === '/merchant/orders/order-1':
        return answer(orderDetails);
      case path === '/merchant/orders':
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
      case path === '/merchant/store/reviews':
        return answer(
          pageOf([
            {
              id: 'revw-1',
              target: 'stores',
              targetId: 'store-1',
              customerId: 'cust-1',
              customerName: 'Mona',
              rating: 1,
              comment: 'Bad',
              createdAtUtc: '2026-12-01T10:00:00Z',
              editedAtUtc: null,
              isRemoved: true,
              removedReason: 'Abuse',
              storeId: 'store-1',
            },
          ]),
        );
      case path === '/files/mine':
        return answer([
          {
            id: 'file-1',
            key: 'k1',
            purpose: 'store-media',
            fileName: 'logo.png',
            contentType: 'image/png',
            sizeInBytes: 123,
            url: 'https://example.test/k1',
            createdAtUtc: '2026-12-01T10:00:00Z',
          },
        ]);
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
      default:
        return answer(pageOf([]));
    }
  });
  const mutate = (method: string) =>
    vi.fn((path: string, o?: { body?: unknown; schema?: { parse: (v: unknown) => unknown } }) => {
      calls.push({ method, path, body: o?.body });
      const value =
        path === '/merchant/stock' || path === '/merchant/stock/import'
          ? { lines: 1, productsChanged: 1 }
          : path === '/files'
            ? {
                id: 'file-2',
                key: 'k2',
                purpose: 'product-media',
                fileName: 'a.png',
                contentType: 'image/png',
                sizeInBytes: 10,
                url: 'https://example.test/k2',
                createdAtUtc: '2026-12-01T10:00:00Z',
              }
            : path === '/merchant/products' || path === '/merchant/offers'
              ? { id: 'new-1' }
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

describe('vendor helpers', () => {
  it('parses features, numbers, capabilities and offer dates', () => {
    expect(featuresFromText(' a \n\n b ')).toEqual(['a', 'b']);
    expect(parseInteger('3')).toBe(3);
    expect(parseInteger('3.5')).toBeNull();
    expect(capabilityFlags(1 | 4)).toEqual(['products', 'activities']);
    expect(toUtcIso('')).toBeNull();
    expect(toUtcIso(toLocalInput('2026-12-01T10:00:00Z'))).toBe('2026-12-01T10:00:00.000Z');
  });

  it('flattens the category tree with indentation', () => {
    const options = flattenCategories(
      [
        {
          id: 'a',
          slug: 'a',
          name: { en: 'A' },
          isActive: true,
          children: [{ id: 'b', slug: 'b', name: { en: 'B' }, isActive: true, children: [] }],
        },
      ],
      'en',
    );
    expect(options).toEqual([
      { value: 'a', label: 'A' },
      { value: 'b', label: '— B' },
    ]);
  });
});

describe('vendor dashboard', () => {
  it('shows my store summary and marks bookables deferred, with no booking link', async () => {
    renderVendor('/');
    expect(await screen.findByText('SS-100001')).toBeInTheDocument();
    expect(screen.getByText('Profile edit waiting for review')).toBeInTheDocument();
    expect(screen.getByText('Deferred')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /booking|bookable/i })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Products' })).toBeInTheDocument();
  });

  it('explains the not-linked state instead of empty screens', async () => {
    renderVendor('/', 'merchant', false);
    expect(await screen.findByText(/No store linked yet/)).toBeInTheDocument();
  });

  it('tells a staff account this dashboard is not for it', async () => {
    renderVendor('/', 'staff');
    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Products' })).not.toBeInTheDocument();
  });
});

describe('my store', () => {
  it('shows pending edit, media rejection reason and read-only settings; submits profile and location', async () => {
    const { calls, user } = renderVendor('/store');
    expect(await screen.findByText(/Blurry logo/)).toBeInTheDocument();
    expect(screen.getByText(/waiting for the team; the current approved name/)).toBeInTheDocument();
    expect(screen.getByText(/no owner endpoint edits them/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Submit edit for review' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/merchant/store/profile',
        body: { sourceLanguage: 'en', name: 'Store One', description: 'Desc' },
      }),
    );
    await user.click(screen.getByRole('button', { name: 'Save location' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/merchant/store/location',
        body: { latitude: 27.9, longitude: 34.3, address: 'Naama Bay' },
      }),
    );
  });

  it('removes store media only after confirmation', async () => {
    const { calls, user } = renderVendor('/store');
    await user.click(await screen.findByRole('button', { name: 'Remove photo' }));
    expect(calls).toEqual([]);
    await user.click(screen.getAllByRole('button', { name: 'Remove photo' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'DELETE',
        path: '/merchant/store/media/media-1',
        body: undefined,
      }),
    );
  });
});

describe('my products', () => {
  it('lists products with approval state and creates one in a picked category', async () => {
    const { calls, user } = renderVendor('/products');
    expect(await screen.findByRole('link', { name: 'Mask' })).toBeInTheDocument();
    expect(screen.getAllByText('Rejected').length).toBeGreaterThan(0);
    await user.type(screen.getByLabelText('Name'), 'Fins');
    await user.type(screen.getByLabelText('Price'), '250');
    await user.click(screen.getByRole('button', { name: 'Create' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/merchant/products',
        body: {
          categoryId: 'pcat-1',
          sourceLanguage: 'en',
          name: 'Fins',
          description: null,
          features: [],
          price: 250,
          barcode: null,
          sku: null,
          initialStock: 0,
        },
      }),
    );
  });

  it('shows the rejection reason, archives after confirmation, and applies stock', async () => {
    const { calls, user } = renderVendor('/products/prod-1');
    expect(await screen.findByText(/Photo is unclear/)).toBeInTheDocument();
    expect(await screen.findByText('Manual')).toBeInTheDocument();

    await user.type(screen.getByLabelText('Quantity'), '7');
    await user.click(screen.getByRole('button', { name: 'Apply stock' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/merchant/stock',
        body: {
          reference: null,
          lines: [{ productId: 'prod-1', variantId: null, sku: null, mode: 'set', quantity: 7 }],
        },
      }),
    );

    await user.click(screen.getByRole('button', { name: 'Archive product' }));
    await user.click(screen.getAllByRole('button', { name: 'Archive product' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/merchant/products/prod-1/archive',
        body: undefined,
      }),
    );
  });

  it('adds a variant and an extra', async () => {
    const { calls, user } = renderVendor('/products/prod-1');
    await screen.findByText(/Photo is unclear/);
    const colors = screen.getAllByLabelText('Color');
    await user.type(colors.at(-1)!, 'Red');
    await user.click(screen.getByRole('button', { name: 'Add variant' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/merchant/products/prod-1/variants',
        body: { color: 'Red', size: null, sku: null, initialStock: 0 },
      }),
    );
    const extraNames = screen.getAllByLabelText('Extra name');
    await user.type(extraNames.at(-1)!, 'Engraving');
    const prices = screen.getAllByLabelText('Price');
    await user.type(prices.at(-1)!, '30');
    await user.click(screen.getByRole('button', { name: 'Add extra' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/merchant/products/prod-1/extras',
        body: { name: 'Engraving', price: 30, isAvailable: true },
      }),
    );
  });
});

describe('offers, stock, orders, reviews, files, notifications', () => {
  it('shows offer rejection, edits terms and cancels after confirmation', async () => {
    const { calls, user } = renderVendor('/offers');
    expect(await screen.findByText(/Period overlaps a sale/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Edit offer' }));
    await waitFor(() => {
      const call = calls.find((c) => c.method === 'PUT' && c.path === '/merchant/offers/offer-1');
      const body = call?.body as { productId: string; kind: string; value: number };
      expect(body.productId).toBe('prod-1');
      expect(body.kind).toBe('percent');
      expect(body.value).toBe(10);
    });
    await user.click(screen.getByRole('button', { name: 'Cancel offer' }));
    await user.click(screen.getAllByRole('button', { name: 'Cancel offer' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'DELETE',
        path: '/merchant/offers/offer-1',
        body: undefined,
      }),
    );
  });

  it('changes stock by SKU and imports a CSV as multipart', async () => {
    const { calls, user } = renderVendor('/stock');
    await user.type(await screen.findByLabelText('SKU'), 'SKU1');
    await user.type(screen.getByLabelText('Quantity'), '9');
    await user.click(screen.getByRole('button', { name: 'Apply' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'PUT',
        path: '/merchant/stock',
        body: {
          reference: null,
          lines: [{ productId: null, variantId: null, sku: 'SKU1', mode: 'set', quantity: 9 }],
        },
      }),
    );
    const csv = new File(['sku,quantity\nSKU1,3\n'], 'stock.csv', { type: 'text/csv' });
    await user.upload(screen.getByLabelText('CSV file'), csv);
    await user.click(screen.getByRole('button', { name: 'Import' }));
    await waitFor(() => {
      const call = calls.find((c) => c.path === '/merchant/stock/import');
      expect(call?.body).toBeInstanceOf(FormData);
    });
    expect(await screen.findByText(/Applied: 1 lines/)).toBeInTheDocument();
  });

  it('keeps orders read-only in list and detail', async () => {
    const { user } = renderVendor('/orders');
    expect(await screen.findByRole('link', { name: 'ORD-1' })).toBeInTheDocument();
    expect(screen.getByText(/read-only here/)).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'ORD-1' }));
    expect(await screen.findByText('Mona')).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Contacted|Paid|Shipped|Delivered|Cancel/ }),
    ).not.toBeInTheDocument();
  });

  it('shows reviews read-only with the removal reason', async () => {
    renderVendor('/reviews');
    expect(await screen.findByText('Bad')).toBeInTheDocument();
    expect(screen.getByText(/Removal reason: Abuse/)).toBeInTheDocument();
    expect(screen.getByText(/no endpoint to reply/)).toBeInTheDocument();
  });

  it('uploads and deletes my files', async () => {
    const { calls, user } = renderVendor('/files');
    expect(await screen.findByText('logo.png')).toBeInTheDocument();
    const image = new File(['x'], 'a.png', { type: 'image/png' });
    await user.upload(screen.getByLabelText(/Upload a photo/), image);
    await user.click(screen.getByRole('button', { name: 'Upload' }));
    await waitFor(() => {
      const call = calls.find((c) => c.path === '/files');
      expect(call?.body).toBeInstanceOf(FormData);
      expect((call?.body as FormData).get('purpose')).toBe('store-media');
    });
    await user.click(screen.getByRole('button', { name: 'Delete' }));
    await user.click(screen.getAllByRole('button', { name: 'Delete' }).at(-1)!);
    await waitFor(() =>
      expect(calls).toContainEqual({ method: 'DELETE', path: '/files/file-1', body: undefined }),
    );
  });

  it('marks a notification read', async () => {
    const { calls, user } = renderVendor('/notifications');
    expect(await screen.findByText('New order')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Mark as read' }));
    await waitFor(() =>
      expect(calls).toContainEqual({
        method: 'POST',
        path: '/notifications/n1/read',
        body: undefined,
      }),
    );
  });
});
