'use client';

import type { Transport } from '@souqsharm/api-client';
import { Alert, Button, Input } from '@souqsharm/ui';
import { useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { runtime } from '../../app/runtime';
import {
  AuthField,
  authFailure,
  codeProblem,
  passwordProblem,
  serverFieldErrors,
  useCooldown,
  type AuthFailure,
} from '../auth/form-helpers';
import { forgotPassword, resetPassword } from '../auth/identity-api';

type Errors = Partial<Record<string, string>>;

/**
 * Forgot password, then reset in the same page: the identifier is kept only in memory between the two
 * steps, never in the address. The backend always answers 202 with the same body, so the sent message
 * is generic whether the account exists or not; only rate limiting and transport failures differ.
 */
export function ForgotPasswordForm({ transport = runtime.transport }: { transport?: Transport }) {
  const { t } = useTranslation();
  const baseId = useId();
  const cooldown = useCooldown();
  const [identifier, setIdentifier] = useState('');
  const [sentTo, setSentTo] = useState<string | null>(null);
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [pending, setPending] = useState(false);

  async function send(value: string) {
    setPending(true);
    setFailure(null);
    try {
      await forgotPassword(transport, value.trim());
      setSentTo(value.trim());
      cooldown.start();
    } catch (error) {
      setErrors(serverFieldErrors(error));
      setFailure(authFailure(error));
    } finally {
      setPending(false);
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    if (!identifier.trim()) {
      setErrors({ identifier: t('auth.validation.identifierRequired') });
      return;
    }
    setErrors({});
    await send(identifier);
  }

  if (sentTo !== null) {
    return (
      <div className="mx-auto flex w-full max-w-md flex-col gap-4">
        <h1 className="text-xl font-extrabold">{t('auth.forgot.sentTitle')}</h1>
        <Alert tone="info" role="status">
          {t('auth.forgot.sentBody')}
        </Alert>
        {failure ? (
          <Alert tone="danger" role="alert">
            {t(`auth.failure.${failure}`)}
          </Alert>
        ) : null}
        <ResetPasswordForm transport={transport} initialIdentifier={sentTo} embedded />
        <Button
          variant="secondary"
          disabled={pending || cooldown.remaining > 0}
          onClick={() => void send(sentTo)}
        >
          {cooldown.remaining > 0
            ? t('auth.forgot.resendIn', { seconds: cooldown.remaining })
            : t('auth.forgot.resend')}
        </Button>
      </div>
    );
  }

  return (
    <form
      onSubmit={(event) => void submit(event)}
      noValidate
      className="mx-auto flex w-full max-w-md flex-col gap-4"
    >
      <h1 className="text-xl font-extrabold">{t('auth.forgot.title')}</h1>
      <p className="text-sm text-muted">{t('auth.forgot.intro')}</p>
      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}
      <AuthField
        id={`${baseId}-identifier`}
        label={t('auth.forgot.identifier')}
        error={errors['identifier']}
      >
        <Input
          id={`${baseId}-identifier`}
          name="identifier"
          type="text"
          dir="ltr"
          autoComplete="username"
          inputMode="email"
          value={identifier}
          onChange={(event) => setIdentifier(event.target.value)}
          aria-invalid={errors['identifier'] ? true : undefined}
          aria-describedby={errors['identifier'] ? `${baseId}-identifier-error` : undefined}
        />
      </AuthField>
      <Button type="submit" pending={pending}>
        {pending ? t('auth.forgot.pending') : t('auth.forgot.submit')}
      </Button>
      <div className="flex flex-wrap items-center justify-between gap-2 text-sm font-semibold">
        <a href="/" className="text-primary underline-offset-4 hover:underline">
          {t('signIn.submit')}
        </a>
        <a href="/reset-password" className="text-primary underline-offset-4 hover:underline">
          {t('auth.forgot.haveCode')}
        </a>
      </div>
    </form>
  );
}

/**
 * Reset with the emailed code. A wrong or expired code is one generic message (the backend does not
 * distinguish, and an unknown account answers the same), a weak password is a field error, and success
 * ends every session, so the next step is a fresh sign-in.
 */
export function ResetPasswordForm({
  transport = runtime.transport,
  initialIdentifier = '',
  embedded = false,
}: {
  transport?: Transport;
  initialIdentifier?: string;
  embedded?: boolean;
}) {
  const { t } = useTranslation();
  const baseId = useId();
  const [identifier, setIdentifier] = useState(initialIdentifier);
  const [code, setCode] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [done, setDone] = useState(false);
  const [pending, setPending] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const checked: Errors = {};
    if (!identifier.trim()) checked['identifier'] = t('auth.validation.identifierRequired');
    const codeError = codeProblem(code);
    if (codeError) checked['code'] = t(`auth.validation.${codeError}`);
    const passwordError = passwordProblem(newPassword);
    if (passwordError) checked['newPassword'] = t(`auth.validation.${passwordError}`);
    else if (confirmPassword !== newPassword) {
      checked['confirmPassword'] = t('auth.validation.passwordMismatch');
    }
    setErrors(checked);
    setFailure(null);
    if (Object.keys(checked).length > 0) return;

    setPending(true);
    try {
      await resetPassword(transport, {
        identifier: identifier.trim(),
        code: code.trim(),
        newPassword,
      });
      setDone(true);
    } catch (error) {
      setErrors(serverFieldErrors(error));
      setFailure(authFailure(error));
    } finally {
      // The code and passwords never stay in the form after an attempt.
      setCode('');
      setNewPassword('');
      setConfirmPassword('');
      setPending(false);
    }
  }

  if (done) {
    return (
      <div className="flex flex-col gap-4">
        <Alert tone="success" role="status" title={t('auth.reset.doneTitle')}>
          {t('auth.reset.doneBody')}
        </Alert>
        <Button asChild>
          <a href="/">{t('signIn.submit')}</a>
        </Button>
      </div>
    );
  }

  const field = (name: string) => ({
    id: `${baseId}-${name}`,
    'aria-invalid': errors[name] ? true : undefined,
    'aria-describedby': errors[name] ? `${baseId}-${name}-error` : undefined,
  });

  return (
    <form
      onSubmit={(event) => void submit(event)}
      noValidate
      className={
        embedded ? 'flex w-full flex-col gap-4' : 'mx-auto flex w-full max-w-md flex-col gap-4'
      }
    >
      {!embedded ? (
        <>
          <h1 className="text-xl font-extrabold">{t('auth.reset.title')}</h1>
          <p className="text-sm text-muted">{t('auth.reset.intro')}</p>
        </>
      ) : null}
      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}
      {!embedded ? (
        <AuthField
          id={`${baseId}-identifier`}
          label={t('auth.reset.identifier')}
          error={errors['identifier']}
        >
          <Input
            {...field('identifier')}
            name="identifier"
            type="text"
            dir="ltr"
            autoComplete="username"
            inputMode="email"
            value={identifier}
            onChange={(event) => setIdentifier(event.target.value)}
          />
        </AuthField>
      ) : null}
      <AuthField id={`${baseId}-code`} label={t('auth.reset.code')} error={errors['code']}>
        <Input
          {...field('code')}
          name="code"
          type="text"
          dir="ltr"
          autoComplete="one-time-code"
          inputMode="numeric"
          value={code}
          onChange={(event) => setCode(event.target.value)}
        />
      </AuthField>
      <AuthField
        id={`${baseId}-newPassword`}
        label={t('auth.reset.newPassword')}
        error={errors['newPassword']}
      >
        <Input
          {...field('newPassword')}
          name="newPassword"
          type="password"
          dir="ltr"
          autoComplete="new-password"
          value={newPassword}
          onChange={(event) => setNewPassword(event.target.value)}
        />
      </AuthField>
      <AuthField
        id={`${baseId}-confirmPassword`}
        label={t('auth.reset.confirmPassword')}
        error={errors['confirmPassword']}
      >
        <Input
          {...field('confirmPassword')}
          name="confirmPassword"
          type="password"
          dir="ltr"
          autoComplete="new-password"
          value={confirmPassword}
          onChange={(event) => setConfirmPassword(event.target.value)}
        />
      </AuthField>
      <Button type="submit" pending={pending}>
        {pending ? t('auth.reset.pending') : t('auth.reset.submit')}
      </Button>
      {!embedded ? (
        <a
          href="/forgot-password"
          className="text-center text-sm font-semibold text-primary underline-offset-4 hover:underline"
        >
          {t('auth.reset.requestNew')}
        </a>
      ) : null}
    </form>
  );
}
