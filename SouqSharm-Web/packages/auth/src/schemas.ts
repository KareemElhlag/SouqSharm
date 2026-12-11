import { z } from 'zod';

/**
 * Only the fields the shell uses. Shapes are read from the backend code (MeResponse, AccountSummary, StaffResponse),
 * not from an OpenAPI snapshot, and assume the API's default camelCase JSON. The first run against a live API (P1) confirms them.
 */
export const accountTypeSchema = z.enum(['individual', 'merchant', 'staff']);
export type AccountType = z.infer<typeof accountTypeSchema>;

export const accountSchema = z.object({
  id: z.string(),
  accountType: accountTypeSchema,
  displayName: z.string(),
  isVerified: z.boolean(),
  preferredLanguage: z.string(),
});
export type Account = z.infer<typeof accountSchema>;

/** GET /api/identity/me */
export const meSchema = z.object({
  account: accountSchema,
  email: z.string().nullable().optional(),
  emailConfirmed: z.boolean().optional(),
  status: z.string(),
});

/** GET /api/admin/me (staff only): the member and the permissions the admin UI uses to show or hide sections. */
export const staffMeSchema = z.object({
  id: z.string(),
  name: z.string(),
  email: z.string(),
  status: z.string(),
  permissions: z.array(z.string()),
});
