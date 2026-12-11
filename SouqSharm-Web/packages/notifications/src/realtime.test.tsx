import { ApiError, type Transport } from '@souqsharm/api-client';
import { UiProvider } from '@souqsharm/ui';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { NotificationsRealtime } from './react';
import { createNotificationsRealtime, type HubConnectionLike } from './realtime';

class FakeConnection implements HubConnectionLike {
  handlers = new Map<string, (payload: unknown) => void>();
  closeHandler: ((error?: Error) => void) | null = null;
  started = false;
  stopped = false;
  failStart = false;

  on(method: string, handler: (payload: unknown) => void) {
    this.handlers.set(method, handler);
  }
  onclose(handler: (error?: Error) => void) {
    this.closeHandler = handler;
  }
  start() {
    if (this.failStart) return Promise.reject(new Error('negotiate 401'));
    this.started = true;
    return Promise.resolve();
  }
  stop() {
    this.stopped = true;
    return Promise.resolve();
  }
  push(payload: unknown) {
    this.handlers.get('notificationReceived')?.(payload);
  }
  drop() {
    this.closeHandler?.(new Error('connection lost'));
  }
}

const item = (id: string) => ({
  id,
  type: 'store.approved',
  title: 'Store approved',
  body: 'Your store is live.',
  data: null,
  createdAtUtc: '2026-12-12T00:00:00Z',
  readAtUtc: null,
});

function transportWith(me: () => Promise<unknown>) {
  return {
    get: vi.fn(me),
    post: vi.fn(),
    put: vi.fn(),
    patch: vi.fn(),
    delete: vi.fn(),
    request: vi.fn(),
  } as unknown as Transport;
}

const flush = () => act(() => Promise.resolve());

describe('notifications realtime client', () => {
  it('syncs on connect, delivers pushes once, and ignores malformed payloads', async () => {
    const connection = new FakeConnection();
    const onNotification = vi.fn();
    const onSync = vi.fn();
    const client = createNotificationsRealtime({
      transport: transportWith(() => Promise.resolve({})),
      createConnection: () => connection,
      onNotification,
      onSync,
    });
    client.start();
    await flush();
    expect(client.status()).toBe('connected');
    expect(onSync).toHaveBeenCalledTimes(1);

    connection.push(item('n1'));
    connection.push(item('n1'));
    connection.push({ nope: true });
    connection.push(item('n2'));
    expect(onNotification).toHaveBeenCalledTimes(2);
    expect(onNotification.mock.calls[0]?.[0]).toMatchObject({ id: 'n1', title: 'Store approved' });
    client.stop();
    expect(connection.stopped).toBe(true);
    expect(client.status()).toBe('idle');
  });

  it('reconnects with backoff after a drop, re-checking the session first, then resyncs', async () => {
    vi.useFakeTimers();
    try {
      const connections: FakeConnection[] = [];
      const transport = transportWith(() => Promise.resolve({}));
      const onSync = vi.fn();
      const client = createNotificationsRealtime({
        transport,
        createConnection: () => {
          const next = new FakeConnection();
          connections.push(next);
          return next;
        },
        onNotification: vi.fn(),
        onSync,
        delays: [1_000, 2_000],
      });
      client.start();
      await vi.waitFor(() => expect(client.status()).toBe('connected'));
      connections[0]?.drop();
      expect(client.status()).toBe('reconnecting');
      await vi.advanceTimersByTimeAsync(1_000);
      expect(transport.get).toHaveBeenCalledWith('/identity/me');
      await vi.waitFor(() => expect(client.status()).toBe('connected'));
      expect(connections).toHaveLength(2);
      expect(onSync).toHaveBeenCalledTimes(2);
      client.stop();
    } finally {
      vi.useRealTimers();
    }
  });

  it('stops instead of reconnecting forever when the session was revoked', async () => {
    vi.useFakeTimers();
    try {
      const connection = new FakeConnection();
      const unauthorized = new ApiError({ kind: 'unauthorized', status: 401, message: 'gone' });
      const client = createNotificationsRealtime({
        transport: transportWith(() => Promise.reject(unauthorized)),
        createConnection: () => connection,
        onNotification: vi.fn(),
        onSync: vi.fn(),
        delays: [1_000, 2_000],
      });
      client.start();
      await vi.waitFor(() => expect(client.status()).toBe('connected'));
      connection.drop();
      await vi.advanceTimersByTimeAsync(1_000);
      expect(client.status()).toBe('stopped');
      await vi.advanceTimersByTimeAsync(60_000);
      expect(client.status()).toBe('stopped');
    } finally {
      vi.useRealTimers();
    }
  });

  it('goes offline after the last backoff delay instead of hammering the hub', async () => {
    vi.useFakeTimers();
    try {
      let created = 0;
      const client = createNotificationsRealtime({
        transport: transportWith(() => Promise.resolve({})),
        createConnection: () => {
          created += 1;
          const next = new FakeConnection();
          next.failStart = true;
          return next;
        },
        onNotification: vi.fn(),
        onSync: vi.fn(),
        delays: [100, 100],
      });
      client.start();
      await vi.advanceTimersByTimeAsync(1_000);
      expect(client.status()).toBe('offline');
      expect(created).toBe(3);
      client.stop();
    } finally {
      vi.useRealTimers();
    }
  });

  it('stop cancels a pending reconnect (logout)', async () => {
    vi.useFakeTimers();
    try {
      const connections: FakeConnection[] = [];
      const client = createNotificationsRealtime({
        transport: transportWith(() => Promise.resolve({})),
        createConnection: () => {
          const next = new FakeConnection();
          connections.push(next);
          return next;
        },
        onNotification: vi.fn(),
        onSync: vi.fn(),
        delays: [1_000],
      });
      client.start();
      await vi.waitFor(() => expect(client.status()).toBe('connected'));
      connections[0]?.drop();
      client.stop();
      await vi.advanceTimersByTimeAsync(10_000);
      expect(connections).toHaveLength(1);
      expect(client.status()).toBe('idle');
    } finally {
      vi.useRealTimers();
    }
  });
});

describe('NotificationsRealtime banner and count', () => {
  it('bumps the unread count, invalidates the inbox and shows the arrival', async () => {
    const connection = new FakeConnection();
    const queryClient = new QueryClient();
    queryClient.setQueryData(['notifications', 'unread-count'], { count: 2 });
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries');
    render(
      <UiProvider initialLanguage="en">
        <QueryClientProvider client={queryClient}>
          <NotificationsRealtime
            transport={transportWith(() => Promise.resolve({}))}
            enabled
            accountId="u1"
            notificationsHref="/admin/notifications"
            createConnection={() => connection}
          />
        </QueryClientProvider>
      </UiProvider>,
    );
    await flush();
    act(() => connection.push(item('n9')));
    expect(await screen.findByText('Store approved')).toBeInTheDocument();
    expect(screen.getByText('Your store is live.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Open notifications' })).toHaveAttribute(
      'href',
      '/admin/notifications',
    );
    expect(queryClient.getQueryData(['notifications', 'unread-count'])).toEqual({ count: 3 });
    await waitFor(() => expect(invalidate).toHaveBeenCalledWith({ queryKey: ['notifications'] }));
  });

  it('does not connect while disabled', async () => {
    const createConnection = vi.fn(() => new FakeConnection());
    render(
      <UiProvider initialLanguage="en">
        <QueryClientProvider client={new QueryClient()}>
          <NotificationsRealtime
            transport={transportWith(() => Promise.resolve({}))}
            enabled={false}
            accountId="u1"
            notificationsHref="/vendor/notifications"
            createConnection={createConnection}
          />
        </QueryClientProvider>
      </UiProvider>,
    );
    await flush();
    expect(createConnection).not.toHaveBeenCalled();
  });
});
