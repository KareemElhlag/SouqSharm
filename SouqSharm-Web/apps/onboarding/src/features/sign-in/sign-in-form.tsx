'use client';

import { homeFor, useSession } from '@souqsharm/auth';
import { Alert, Button, Input, StatusPanel } from '@souqsharm/ui';
import { LogIn } from 'lucide-react';
import { useEffect, useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { failureKey, validateSignIn, type SignInFieldErrors } from './sign-in-schema';

/**
 * Sign-in for the web dashboards. The API sets the session cookies itself (clientType "web"); this form never
 * sees or keeps a token. After sign-in it goes to the dashboard of the account type, by a path chosen here,
 * not by anything in the address.
 */
export function SignInForm({
  navigate = (path: string) => window.location.assign(path),
}: {
  navigate?: (path: string) => void;
}) {
  const { t } = useTranslation();
  const session = useSession();
  const ids = { identifier: useId(), password: useId(), error: useId() };
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [fieldErrors, setFieldErrors] = useState<SignInFieldErrors>({});
  const [failure, setFailure] = useState<ReturnType<typeof failureKey> | null>(null);
  const [pending, setPending] = useState(false);

  const home = session.status === 'authenticated' ? homeFor(session.account.accountType) : null;
  useEffect(() => {
    if (home) navigate(home);
  }, [home, navigate]);

  if (session.status === 'authenticated') {
    return (
      <StatusPanel role="status" icon={<LogIn className="size-8" />} title={t('signIn.title')}>
        {t('signIn.opening', { name: session.account.displayName })}
      </StatusPanel>
    );
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const checked = validateSignIn({ identifier, password });
    if (!checked.ok) {
      setFieldErrors(checked.errors);
      setFailure(null);
      return;
    }
    setFieldErrors({});
    setFailure(null);
    setPending(true);
    try {
      await session.signIn({ identifier, password });
      setPassword('');
    } catch (error) {
      setFailure(failureKey(error));
      setPassword('');
    } finally {
      setPending(false);
    }
  }

  const identifierError = fieldErrors.identifier;
  const passwordError = fieldErrors.password;

  return (
    <form
      onSubmit={(event) => void submit(event)}
      noValidate
      className="mx-auto flex w-full max-w-md flex-col gap-4"
    >
      <h1 className="text-xl font-extrabold">{t('signIn.title')}</h1>
      <p className="text-sm text-muted">{t('signIn.intro')}</p>

      {failure ? (
        <Alert tone="danger" role="alert" id={ids.error}>
          {t(`signIn.errors.${failure}`)}
        </Alert>
      ) : null}

      <div className="flex flex-col gap-1">
        <label htmlFor={ids.identifier} className="text-sm font-semibold">
          {t('signIn.identifier')}
        </label>
        <Input
          id={ids.identifier}
          name="identifier"
          type="text"
          dir="ltr"
          autoComplete="username"
          inputMode="email"
          value={identifier}
          onChange={(event) => setIdentifier(event.target.value)}
          aria-invalid={identifierError ? true : undefined}
          aria-describedby={identifierError ? `${ids.identifier}-error` : undefined}
        />
        {identifierError ? (
          <p id={`${ids.identifier}-error`} className="text-sm text-danger-fg">
            {t(`signIn.errors.${identifierError}`)}
          </p>
        ) : null}
      </div>

      <div className="flex flex-col gap-1">
        <label htmlFor={ids.password} className="text-sm font-semibold">
          {t('signIn.passwordLabel')}
        </label>
        <Input
          id={ids.password}
          name="password"
          type="password"
          dir="ltr"
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          aria-invalid={passwordError ? true : undefined}
          aria-describedby={passwordError ? `${ids.password}-error` : undefined}
        />
        {passwordError ? (
          <p id={`${ids.password}-error`} className="text-sm text-danger-fg">
            {t(`signIn.errors.${passwordError}`)}
          </p>
        ) : null}
      </div>

      <Button type="submit" pending={pending}>
        {pending ? t('signIn.pending') : t('signIn.submit')}
      </Button>

      <div className="flex flex-wrap items-center justify-between gap-2 text-sm font-semibold">
        <a href="/register" className="text-primary underline-offset-4 hover:underline">
          {t('signIn.createAccount')}
        </a>
        <a href="/forgot-password" className="text-primary underline-offset-4 hover:underline">
          {t('signIn.forgotPassword')}
        </a>
      </div>
    </form>
  );
}
