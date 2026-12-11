import { z } from 'zod';

/** The same words as the UI's DataErrorKind, so a caught error can be handed to <DataState> as it is. */
export type ApiErrorKind =
  'offline' | 'timeout' | 'forbidden' | 'unauthorized' | 'validation' | 'request';

export type FieldError = {
  readonly field: string | null;
  readonly code: string;
  readonly message: string;
};

/**
 * The API's single error shape (ErrorResponse in the backend, read from code, not from an OpenAPI snapshot):
 * status, code, title, message, traceId, timestamp and, for validation only, errors[{field, code, message}].
 * `message` is already in the caller's language because the transport sends Accept-Language.
 */
export const errorBodySchema = z.object({
  status: z.number().optional(),
  code: z.string().optional(),
  title: z.string().optional(),
  message: z.string().optional(),
  traceId: z.string().optional(),
  errors: z
    .array(
      z.object({ field: z.string().nullable().optional(), code: z.string(), message: z.string() }),
    )
    .optional(),
});

export type ErrorBody = z.infer<typeof errorBodySchema>;

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number | undefined;
  readonly code: string | undefined;
  readonly traceId: string | undefined;
  readonly fieldErrors: readonly FieldError[];

  constructor(init: {
    kind: ApiErrorKind;
    message: string;
    status?: number | undefined;
    code?: string | undefined;
    traceId?: string | undefined;
    fieldErrors?: readonly FieldError[] | undefined;
    cause?: unknown;
  }) {
    super(init.message, init.cause === undefined ? undefined : { cause: init.cause });
    this.name = 'ApiError';
    this.kind = init.kind;
    this.status = init.status;
    this.code = init.code;
    this.traceId = init.traceId;
    this.fieldErrors = init.fieldErrors ?? [];
  }
}

export function isApiError(value: unknown): value is ApiError {
  return value instanceof ApiError;
}

/** What <DataState> needs from a failure. Anything that is not an ApiError counts as a failed request. */
export function toDataError(error: unknown): {
  kind: ApiErrorKind;
  message?: string | undefined;
  traceId?: string | undefined;
} {
  if (isApiError(error)) {
    return { kind: error.kind, message: error.message, traceId: error.traceId };
  }
  return { kind: 'request' };
}
