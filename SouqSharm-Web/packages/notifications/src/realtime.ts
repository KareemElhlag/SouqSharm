import { CSRF_COOKIE, CSRF_HEADER, isApiError, type Transport } from '@souqsharm/api-client';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { notificationItemSchema, type NotificationItem } from './schemas';

export const NOTIFICATIONS_HUB_URL = '/hubs/notifications';
export const NOTIFICATION_RECEIVED = 'notificationReceived';

export type RealtimeStatus =
  'idle' | 'connecting' | 'connected' | 'reconnecting' | 'offline' | 'stopped';

/** The slice of a SignalR HubConnection this client uses; tests hand in a fake. */
export type HubConnectionLike = {
  on: (method: string, handler: (payload: unknown) => void) => void;
  onclose: (handler: (error?: Error) => void) => void;
  start: () => Promise<void>;
  stop: () => Promise<void>;
};

export type RealtimeClient = {
  readonly start: () => void;
  readonly stop: () => void;
  readonly status: () => RealtimeStatus;
};

export type RealtimeOptions = {
  readonly transport: Transport;
  /** A new, unstarted connection. Defaults to a cookie-authenticated SignalR connection. */
  readonly createConnection?: () => HubConnectionLike;
  readonly onNotification: (notification: NotificationItem) => void;
  /** Called after every (re)connect: refetch the REST list and unread count, the source of truth. */
  readonly onSync: () => void;
  readonly onStatus?: (status: RealtimeStatus) => void;
  /** Reconnect delays in ms; after the last one the client goes offline instead of looping forever. */
  readonly delays?: readonly number[];
  readonly schedule?: (run: () => void, ms: number) => unknown;
  readonly cancel?: (handle: unknown) => void;
};

const DEFAULT_DELAYS: readonly number[] = [1_000, 2_000, 5_000, 10_000, 30_000, 30_000];
const MAX_SEEN = 500;

function readCookie(name: string): string | undefined {
  if (typeof document === 'undefined') return undefined;
  for (const part of document.cookie.split('; ')) {
    const index = part.indexOf('=');
    if (index > 0 && part.slice(0, index) === name) {
      try {
        return decodeURIComponent(part.slice(index + 1));
      } catch {
        return undefined;
      }
    }
  }
  return undefined;
}

/**
 * The real connection. Same-origin, so the browser sends the HttpOnly `__Host-ss_at` access cookie
 * on negotiate and on the WebSocket upgrade, and the API's JWT setup reads it for the hub exactly
 * like for REST (the access_token query fallback exists for mobile, which holds a token; the web
 * frontend never sees one, so no accessTokenFactory is set and nothing token-shaped enters a URL).
 * The readable CSRF cookie is echoed as a header on negotiate, the same double-submit as REST.
 */
export function createHubConnection(hubUrl: string = NOTIFICATIONS_HUB_URL): HubConnectionLike {
  const csrf = readCookie(CSRF_COOKIE);
  // Absolute but same-origin: the SignalR client cannot resolve a relative hub URL by itself.
  const url =
    typeof window === 'undefined' ? hubUrl : new URL(hubUrl, window.location.origin).toString();
  return new HubConnectionBuilder()
    .withUrl(url, {
      withCredentials: true,
      headers: csrf ? { [CSRF_HEADER]: csrf } : {},
    })
    .configureLogging(LogLevel.Warning)
    .build();
}

/**
 * Connection lifecycle with bounded reconnect:
 *
 * - connect → onSync (REST resync covers anything pushed while disconnected);
 * - drop or failed start → wait with backoff, then re-check the session through the transport
 *   (GET /identity/me, which refreshes the cookies once on 401) before reconnecting. That is what
 *   keeps an expired access cookie from failing forever, and a revoked session from reconnecting
 *   forever: when the session is really gone the transport reports it and this client stops;
 * - after the last delay the client goes `offline` and stays there until the next start()
 *   (sign-in, account change, remount) instead of hammering the hub;
 * - stop() is final for this instance: logout and account switches stop, then a fresh instance
 *   starts for the new account, so one account's notifications never reach another's screen.
 *
 * Events are deduplicated by id: a push can race the REST resync that already listed it.
 */
export function createNotificationsRealtime(options: RealtimeOptions): RealtimeClient {
  const createConnection = options.createConnection ?? (() => createHubConnection());
  const delays: readonly number[] = options.delays ?? DEFAULT_DELAYS;
  const schedule = options.schedule ?? ((run: () => void, ms: number) => setTimeout(run, ms));
  const cancel =
    options.cancel ?? ((handle: unknown) => clearTimeout(handle as ReturnType<typeof setTimeout>));

  let status: RealtimeStatus = 'idle';
  let connection: HubConnectionLike | null = null;
  let timer: unknown = null;
  let attempt = 0;
  let running = false;
  const seen = new Set<string>();

  function setStatus(next: RealtimeStatus) {
    status = next;
    options.onStatus?.(next);
  }

  function handlePayload(payload: unknown) {
    const parsed = notificationItemSchema.safeParse(payload);
    if (!parsed.success) return;
    if (seen.has(parsed.data.id)) return;
    seen.add(parsed.data.id);
    if (seen.size > MAX_SEEN) {
      const oldest = seen.values().next().value;
      if (oldest !== undefined) seen.delete(oldest);
    }
    options.onNotification(parsed.data);
  }

  function scheduleReconnect() {
    if (!running) return;
    if (attempt >= delays.length) {
      setStatus('offline');
      return;
    }
    const delay = delays[attempt] ?? 30_000;
    attempt += 1;
    setStatus('reconnecting');
    timer = schedule(() => {
      timer = null;
      void reconnect();
    }, delay);
  }

  async function reconnect() {
    if (!running) return;
    try {
      // Renews the cookies when only the access cookie expired; a revoked/ended session answers
      // 401 after the refresh attempt and the transport marks the session signed out.
      await options.transport.get('/identity/me');
    } catch (error) {
      if (isApiError(error) && error.kind === 'unauthorized') {
        running = false;
        setStatus('stopped');
        return;
      }
      // Offline or server error: still try the hub; its failure schedules the next backoff step.
    }
    if (running) connect();
  }

  function connect() {
    setStatus(attempt === 0 ? 'connecting' : 'reconnecting');
    let next: HubConnectionLike;
    try {
      next = createConnection();
    } catch {
      // A synchronous construction failure is just a failed attempt: back off like a drop.
      scheduleReconnect();
      return;
    }
    connection = next;
    next.on(NOTIFICATION_RECEIVED, handlePayload);
    next.onclose(() => {
      if (connection === next) connection = null;
      scheduleReconnect();
    });
    next.start().then(
      () => {
        if (!running || connection !== next) return;
        attempt = 0;
        setStatus('connected');
        options.onSync();
      },
      () => {
        if (connection === next) connection = null;
        scheduleReconnect();
      },
    );
  }

  return {
    start() {
      if (running) return;
      running = true;
      attempt = 0;
      connect();
    },
    stop() {
      running = false;
      if (timer !== null) {
        cancel(timer);
        timer = null;
      }
      const current = connection;
      connection = null;
      if (current) void current.stop().catch(() => undefined);
      setStatus('idle');
    },
    status: () => status,
  };
}
