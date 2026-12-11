import { createContext, useContext, useEffect, useSyncExternalStore, type ReactNode } from 'react';
import { hasPermission, type SessionState, type SessionStore } from './session-store';
import type { AccountType } from './schemas';

const SessionContext = createContext<SessionStore | null>(null);

export function SessionProvider({ store, children }: { store: SessionStore; children: ReactNode }) {
  useEffect(() => {
    void store.load();
  }, [store]);
  return <SessionContext.Provider value={store}>{children}</SessionContext.Provider>;
}

function useStore(): SessionStore {
  const store = useContext(SessionContext);
  if (!store) throw new Error('useSession must be used inside <SessionProvider>.');
  return store;
}

export function useSession(): SessionState & {
  signOut: () => Promise<void>;
  signIn: SessionStore['signIn'];
  reload: () => Promise<void>;
} {
  const store = useStore();
  const state = useSyncExternalStore(store.subscribe, store.getState, store.getState);
  return { ...state, signOut: store.signOut, signIn: store.signIn, reload: store.load };
}

export type PermissionGateProps = {
  /** Staff permission such as "stores.manage". Omit to gate by account type only. */
  readonly permission?: string;
  /** Require this account type, for example "merchant" for the merchant dashboard. */
  readonly accountType?: AccountType;
  /** Shown while who is signed in is still being read: a skeleton, not a blank. */
  readonly loading: ReactNode;
  /** Shown when the account may not see this. It must say so, never look like an empty list. */
  readonly denied: ReactNode;
  /** Shown when nobody is signed in. */
  readonly signedOut: ReactNode;
  /** Shown when reading the session failed (network, server). */
  readonly failed: ReactNode;
  readonly children: ReactNode;
};

/**
 * Shows `children` only to an account that may see them. This is user-experience only: the API checks every
 * request again, so hiding a screen here never replaces a server permission.
 */
export function PermissionGate({
  permission,
  accountType,
  loading,
  denied,
  signedOut,
  failed,
  children,
}: PermissionGateProps) {
  const session = useSession();
  switch (session.status) {
    case 'loading':
      return <>{loading}</>;
    case 'anonymous':
      return <>{signedOut}</>;
    case 'error':
      return <>{failed}</>;
    case 'authenticated': {
      if (accountType && session.account.accountType !== accountType) return <>{denied}</>;
      if (permission && !hasPermission(session, permission)) return <>{denied}</>;
      return <>{children}</>;
    }
  }
}
