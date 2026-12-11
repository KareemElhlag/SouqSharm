'use client';

import { isApiError } from '@souqsharm/api-client';
import { useEffect, useRef, useState, type ReactNode } from 'react';

export type AuthFailure =
  | 'duplicate'
  | 'tooMany'
  | 'invalidCode'
  | 'alreadyVerified'
  | 'currentIncorrect'
  | 'sessionNotFound'
  | 'generic';

/**
 * Which message a server answer maps to. Status and the stable error code decide, never the message text:
 * 409 is a duplicate on register but "already verified" on the verification endpoints, so the code tells
 * them apart. Forgot-password never reaches here for existence: the backend always answers 202.
 */
export function authFailure(error: unknown): AuthFailure {
  if (!isApiError(error)) return 'generic';
  if (error.status === 429) return 'tooMany';
  if (error.code === 'ID.Otp.AlreadyVerified') return 'alreadyVerified';
  if (error.code?.startsWith('ID.Otp.')) return 'invalidCode';
  if (error.code === 'ID.Password.CurrentIncorrect') return 'currentIncorrect';
  if (error.status === 409) return 'duplicate';
  if (error.status === 404) return 'sessionNotFound';
  return 'generic';
}

/** Server field errors by field name, already localized by the API through Accept-Language. */
export function serverFieldErrors(error: unknown): Record<string, string> {
  const out: Record<string, string> = {};
  if (isApiError(error)) {
    for (const fieldError of error.fieldErrors) {
      if (fieldError.field && out[fieldError.field] === undefined) {
        out[fieldError.field] = fieldError.message;
      }
    }
  }
  return out;
}

/** Client mirror of the backend password policy length (8-128); the server still decides the rest. */
export function passwordProblem(
  password: string,
): 'passwordRequired' | 'passwordShort' | 'passwordLong' | null {
  if (!password) return 'passwordRequired';
  if (password.length < 8) return 'passwordShort';
  if (password.length > 128) return 'passwordLong';
  return null;
}

/** One-time codes are 6 digits (backend OtpSettings.CodeLength). */
export function codeProblem(code: string): 'codeRequired' | 'codeInvalid' | null {
  if (!code.trim()) return 'codeRequired';
  if (!/^\d{6}$/.test(code.trim())) return 'codeInvalid';
  return null;
}

export function emailProblem(email: string): 'emailRequired' | 'emailInvalid' | null {
  if (!email.trim()) return 'emailRequired';
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) return 'emailInvalid';
  return null;
}

/** Loose international shape only; the backend parses and normalizes the real number. */
export function phoneProblem(phone: string): 'phoneRequired' | 'phoneInvalid' | null {
  if (!phone.trim()) return 'phoneRequired';
  if (!/^\+[1-9]\d{6,14}$/.test(phone.trim().replace(/[\s()-]/g, ''))) return 'phoneInvalid';
  return null;
}

/**
 * Resend cooldown mirroring the backend minimum wait between codes (60s default). It only paces the
 * button; the server still enforces its own limits and answers 429.
 */
export function useCooldown(seconds = 60): { remaining: number; start: () => void } {
  const [remaining, setRemaining] = useState(0);
  const timer = useRef<ReturnType<typeof setInterval> | null>(null);

  useEffect(
    () => () => {
      if (timer.current) clearInterval(timer.current);
    },
    [],
  );

  function start() {
    setRemaining(seconds);
    if (timer.current) clearInterval(timer.current);
    timer.current = setInterval(() => {
      setRemaining((value) => {
        if (value <= 1) {
          if (timer.current) clearInterval(timer.current);
          return 0;
        }
        return value - 1;
      });
    }, 1000);
  }

  return { remaining, start };
}

/** Label + control + hint + error, the same shape on every auth form. */
export function AuthField({
  id,
  label,
  hint,
  error,
  children,
}: {
  id: string;
  label: string;
  hint?: string | undefined;
  error?: string | undefined;
  children: ReactNode;
}) {
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={id} className="text-sm font-semibold">
        {label}
      </label>
      {children}
      {hint && !error ? <p className="text-sm text-muted">{hint}</p> : null}
      {error ? (
        <p id={`${id}-error`} className="text-sm text-danger-fg">
          {error}
        </p>
      ) : null}
    </div>
  );
}
