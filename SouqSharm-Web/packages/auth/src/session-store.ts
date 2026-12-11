import { isApiError, toDataError, type Transport } from '@souqsharm/api-client';
import type { Account, Me } from './schemas';
import { meSchema, staffMeSchema } from './schemas';

export type SignInCredentials = { readonly identifier: string; readonly password: string };

export type SessionError = ReturnType<typeof toDataError>;

export type SessionState =
  | {
      readonly status: 'loading';
      readonly account: null;
      readonly me: null;
      readonly permissions: readonly string[];
    }
  | {
      readonly status: 'anonymous';
      readonly account: null;
      readonly me: null;
      readonly permissions: readonly string[];
    }
  | {
      readonly status: 'authenticated';
      readonly account: Account;
      /** The full GET /api/identity/me body: email/phone, confirmation flags and the customer profile. */
      readonly me: Me;
      readonly permissions: readonly string[];
      readonly loadedAt: number;
    }
  | {
      readonly status: 'error';
      readonly account: null;
      readonly me: null;
      readonly permissions: readonly string[];
      readonly error: SessionError;
    };

export type SessionStore = {
  readonly getState: () => SessionState;
  readonly subscribe: (listener: () => void) => () => void;
  /** Reads who is signed in. Safe to call again (for example after the tab regains focus). */
  readonly load: () => Promise<void>;
  /**
   * Signs in with clientType "web": the API sets the cookies, the body carries no token. Throws the ApiError
   * (401 wrong credentials, 403 locked, 429 too many attempts) so the form can say which; on success the account is read.
   */
  readonly signIn: (credentials: SignInCredentials) => Promise<void>;
  /** Ends the session on the server and clears local state. */
  readonly signOut: () => Promise<void>;
  /** Called by the transport when the session cannot be renewed. */
  readonly markSignedOut: () => void;
};

const EMPTY: readonly string[] = [];

export function createSessionStore(options: {
  transport: Transport;
  now?: () => number;
}): SessionStore {
  const { transport } = options;
  const now = options.now ?? (() => Date.now());
  let state: SessionState = { status: 'loading', account: null, me: null, permissions: EMPTY };
  const listeners = new Set<() => void>();
  let loading: Promise<void> | null = null;

  function set(next: SessionState): void {
    state = next;
    listeners.forEach((listener) => listener());
  }

  async function read(): Promise<void> {
    try {
      const me = await transport.get('/identity/me', { schema: meSchema });
      // Only staff accounts have permissions; the endpoint answers 403 for everyone else, so it is not called for them.
      const staff =
        me.account.accountType === 'staff'
          ? await transport.get('/admin/me', { schema: staffMeSchema })
          : null;
      set({
        status: 'authenticated',
        account: me.account,
        me,
        permissions: staff?.permissions ?? EMPTY,
        loadedAt: now(),
      });
    } catch (error) {
      if (isApiError(error) && error.kind === 'unauthorized') {
        set({ status: 'anonymous', account: null, me: null, permissions: EMPTY });
        return;
      }
      set({
        status: 'error',
        account: null,
        me: null,
        permissions: EMPTY,
        error: toDataError(error),
      });
    }
  }

  return {
    getState: () => state,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    load() {
      loading ??= read().finally(() => {
        loading = null;
      });
      return loading;
    },
    async signIn(credentials) {
      await transport.post('/identity/auth/login', {
        body: {
          identifier: credentials.identifier.trim(),
          password: credentials.password,
          clientType: 'web',
        },
      });
      await read();
      // The login call succeeded but the account could not be read (server error, or the cookie was not kept).
      // Without this the form would go quiet; it must say that sign-in did not complete.
      if (state.status !== 'authenticated') {
        throw state.status === 'error'
          ? new Error(state.error.message ?? 'The account could not be read after sign-in.')
          : new Error('The session was not established after sign-in.');
      }
    },
    async signOut() {
      try {
        await transport.post('/identity/auth/logout');
      } finally {
        // Even if the call failed, this browser no longer shows the account; the cookies expire on their own.
        set({ status: 'anonymous', account: null, me: null, permissions: EMPTY });
      }
    },
    markSignedOut() {
      set({ status: 'anonymous', account: null, me: null, permissions: EMPTY });
    },
  };
}

export function hasPermission(state: SessionState, permission: string): boolean {
  return (
    state.status === 'authenticated' &&
    state.account.accountType === 'staff' &&
    state.permissions.includes(permission)
  );
}
