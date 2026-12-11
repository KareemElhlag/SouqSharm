import { z } from 'zod';

/** Only presence is checked here. Whether the password is right is the server's decision, never the form's. */
export const signInSchema = z.object({
  identifier: z.string().trim().min(1, 'identifierRequired').max(254),
  password: z.string().min(1, 'passwordRequired').max(256),
});

export type SignInErrorKey = 'identifierRequired' | 'passwordRequired';

export type SignInFieldErrors = Partial<Record<'identifier' | 'password', SignInErrorKey>>;

export function validateSignIn(values: {
  identifier: string;
  password: string;
}): { ok: true } | { ok: false; errors: SignInFieldErrors } {
  const result = signInSchema.safeParse(values);
  if (result.success) return { ok: true };
  const errors: SignInFieldErrors = {};
  for (const issue of result.error.issues) {
    const field = issue.path[0];
    if ((field === 'identifier' || field === 'password') && errors[field] === undefined) {
      errors[field] = issue.message as SignInErrorKey;
    }
  }
  return { ok: false, errors };
}

/** Which message the server's answer maps to. 401 and 403 are told apart on purpose: a locked account is not a typo. */
export function failureKey(error: unknown): 'invalid' | 'locked' | 'tooMany' | 'generic' {
  const status =
    typeof error === 'object' && error !== null && 'status' in error
      ? (error as { status?: unknown }).status
      : undefined;
  if (status === 401) return 'invalid';
  if (status === 403) return 'locked';
  if (status === 429) return 'tooMany';
  return 'generic';
}
