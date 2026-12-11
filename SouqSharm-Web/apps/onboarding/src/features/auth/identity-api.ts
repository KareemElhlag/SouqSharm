import type { Transport } from '@souqsharm/api-client';
import { meSchema, type Me } from '@souqsharm/auth';
import { z } from 'zod';

/**
 * The terms version the backend currently requires (Identity:Registration TermsVersion, default "2026-11"
 * in RegistrationSettings). There is no terms page or version endpoint yet, so this constant must be
 * updated together with the backend setting; a stale value answers ID.Terms.Outdated.
 */
export const TERMS_VERSION = '2026-11';

export type RegisterBody = {
  readonly email?: string | undefined;
  readonly phone?: string | undefined;
  readonly password: string;
  readonly firstName: string;
  readonly lastName: string;
  readonly preferredLanguage: string;
  readonly acceptTerms: true;
  readonly termsVersion: string;
};

const registerResponseSchema = z.object({ userId: z.string(), isVerified: z.boolean() });
export type RegisterResponse = z.infer<typeof registerResponseSchema>;

/** POST /api/identity/register/individual — email and phone are both required by the backend. */
export function registerIndividual(transport: Transport, body: RegisterBody) {
  return transport.post('/identity/register/individual', { body, schema: registerResponseSchema });
}

/** POST /api/identity/register/merchant — email or phone, at least one. The team links the store later. */
export function registerMerchant(transport: Transport, body: RegisterBody) {
  return transport.post('/identity/register/merchant', { body, schema: registerResponseSchema });
}

/**
 * POST /api/identity/password/forgot — always 202 with the same body, whether the account exists or not.
 * The code goes to the email stored on the account, even when a phone was typed.
 */
export function forgotPassword(transport: Transport, identifier: string) {
  return transport.post('/identity/password/forgot', { body: { identifier } });
}

/** POST /api/identity/password/reset — code + new password; every session of the account ends. */
export function resetPassword(
  transport: Transport,
  body: { identifier: string; code: string; newPassword: string },
) {
  return transport.post('/identity/password/reset', { body });
}

/** POST /api/identity/password/change — this device stays signed in, all others are signed out. */
export function changePassword(
  transport: Transport,
  body: { currentPassword: string; newPassword: string },
) {
  return transport.post('/identity/password/change', { body });
}

/** POST /api/identity/verification/email/send — code to the stored email; 409 when already confirmed. */
export function sendEmailVerification(transport: Transport) {
  return transport.post('/identity/verification/email/send');
}

/** POST /api/identity/verification/email/confirm — the one-time code from the email. */
export function confirmEmail(transport: Transport, code: string) {
  return transport.post('/identity/verification/email/confirm', { body: { code } });
}

/** PUT /api/identity/me/profile — individual accounts only; returns the same body as GET /me. */
export function updateProfile(
  transport: Transport,
  body: { firstName: string; lastName: string; preferredLanguage: string; city: string | null },
): Promise<Me> {
  return transport.put('/identity/me/profile', { body, schema: meSchema });
}

export const sessionViewSchema = z.object({
  id: z.string(),
  clientType: z.string(),
  deviceName: z.string().nullable().optional(),
  userAgent: z.string().nullable().optional(),
  ipAddress: z.string().nullable().optional(),
  signedInAt: z.string(),
  lastSeenAt: z.string(),
  expiresAt: z.string(),
  isCurrent: z.boolean(),
});
export type SessionView = z.infer<typeof sessionViewSchema>;

/** GET /api/identity/sessions — active sessions (devices), the current one marked. */
export function listSessions(transport: Transport) {
  return transport.get('/identity/sessions', { schema: z.array(sessionViewSchema) });
}

/** DELETE /api/identity/sessions/{id} — ending the current session also clears the web cookies. */
export function endSession(transport: Transport, sessionId: string) {
  return transport.delete(`/identity/sessions/${sessionId}`);
}

/** POST /api/identity/auth/logout-all — every device, including this one. */
export function logoutAll(transport: Transport) {
  return transport.post('/identity/auth/logout-all');
}
