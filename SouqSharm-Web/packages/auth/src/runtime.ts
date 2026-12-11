import { createTransport, type Transport } from '@souqsharm/api-client';
import { createSessionStore, type SessionStore } from './session-store';

export type AppRuntime = { readonly transport: Transport; readonly session: SessionStore };

/**
 * Wires the one transport and the one session store an app needs. When the transport cannot renew the session,
 * the store becomes signed-out, so every screen shows the sign-in step from the same source.
 */
export function createAppRuntime(options: { apiBase: string; language: () => string }): AppRuntime {
  // The store needs the transport (to read /me) and the transport needs the store (to report a lost session).
  // The late binding below breaks that cycle without a global.
  const holder: { store?: SessionStore } = {};
  const transport = createTransport({
    baseUrl: options.apiBase,
    language: options.language,
    onSessionLost: () => holder.store?.markSignedOut(),
  });
  const session = createSessionStore({ transport });
  holder.store = session;
  return { transport, session };
}
