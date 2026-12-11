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
  phone: z.string().nullable().optional(),
  emailConfirmed: z.boolean().optional(),
  phoneConfirmed: z.boolean().optional(),
  status: z.string(),
  lastLoginAt: z.string().nullable().optional(),
  /** Customer profile (individual accounts only; null for merchants and staff). */
  profile: z
    .object({
      firstName: z.string(),
      lastName: z.string(),
      city: z.string().nullable().optional(),
    })
    .nullable()
    .optional(),
});
export type Me = z.infer<typeof meSchema>;

/** GET /api/admin/me (staff only): the member and the permissions the admin UI uses to show or hide sections. */
export const staffMeSchema = z.object({
  id: z.string(),
  name: z.string(),
  email: z.string(),
  status: z.string(),
  permissions: z.array(z.string()),
});
