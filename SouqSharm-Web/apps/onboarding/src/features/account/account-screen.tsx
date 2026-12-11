'use client';

import type { Transport } from '@souqsharm/api-client';
import { homeFor, useSession } from '@souqsharm/auth';
import { Alert, Badge, Button, Input, Select, StatusPanel } from '@souqsharm/ui';
import { LogIn, ServerCrash } from 'lucide-react';
import { useEffect, useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { runtime } from '../../app/runtime';
import {
  AuthField,
  authFailure,
  codeProblem,
  serverFieldErrors,
  useCooldown,
  type AuthFailure,
} from '../auth/form-helpers';
import { confirmEmail, sendEmailVerification, updateProfile } from '../auth/identity-api';
import { ChangePasswordSection, SessionsSection } from './account-security';

type Errors = Partial<Record<string, string>>;

/**
 * My account for every account type: profile (editable for customers, the only type the profile
 * endpoint accepts), email confirmation, password change, and signed-in devices. Staff and merchants
 * reach it from their dashboard navigation; customers land here after sign-in.
 */
export function AccountScreen({
  transport = runtime.transport,
  navigate = (path: string) => window.location.assign(path),
}: {
  transport?: Transport;
  navigate?: (path: string) => void;
}) {
  const { t } = useTranslation();
  const session = useSession();

  if (session.status === 'loading') {
    return (
      <p role="status" className="text-sm text-muted">
        {t('auth.account.loadingSessions')}
      </p>
    );
  }
  if (session.status === 'error') {
    return (
      <StatusPanel
        role="alert"
        icon={<ServerCrash className="size-8" />}
        title={t('auth.account.title')}
        actions={
          <Button variant="secondary" onClick={() => void session.reload()}>
            {t('auth.account.retry')}
          </Button>
        }
      >
        {t('auth.account.loadFailed')}
      </StatusPanel>
    );
  }
  if (session.status === 'anonymous') {
    return (
      <StatusPanel
        role="alert"
        icon={<LogIn className="size-8" />}
        title={t('auth.account.signedOutTitle')}
        actions={
          <>
            <Button asChild>
              <a href="/">{t('signIn.submit')}</a>
            </Button>
            <Button asChild variant="secondary">
              <a href="/register">{t('signIn.createAccount')}</a>
            </Button>
          </>
        }
      >
        {t('auth.account.signedOutBody')}
      </StatusPanel>
    );
  }

  const { account } = session;
  const dashboard = account.accountType === 'individual' ? null : homeFor(account.accountType);

  return (
    <div className="mx-auto flex w-full max-w-2xl flex-col gap-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h1 className="text-xl font-extrabold">{t('auth.account.title')}</h1>
          <p className="text-sm text-muted">{t('auth.account.intro')}</p>
        </div>
        {dashboard ? (
          <Button asChild variant="secondary">
            <a href={dashboard}>{t('auth.account.openDashboard')}</a>
          </Button>
        ) : null}
      </div>

      <ProfileSection transport={transport} />
      <VerifyEmailSection transport={transport} />
      <ChangePasswordSection transport={transport} />
      <SessionsSection transport={transport} navigate={navigate} />

      <div>
        <Button
          variant="secondary"
          onClick={() => {
            void session.signOut().then(() => navigate('/'));
          }}
        >
          {t('shell.account.signOut')}
        </Button>
      </div>
    </div>
  );
}

function ProfileSection({ transport }: { transport: Transport }) {
  const { t } = useTranslation();
  const session = useSession();
  const baseId = useId();
  const me = session.status === 'authenticated' ? session.me : null;
  const account = session.status === 'authenticated' ? session.account : null;
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [city, setCity] = useState('');
  const [preferredLanguage, setPreferredLanguage] = useState('ar');
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [saved, setSaved] = useState(false);
  const [pending, setPending] = useState(false);

  useEffect(() => {
    if (!me || !account) return;
    setFirstName(me.profile?.firstName ?? '');
    setLastName(me.profile?.lastName ?? '');
    setCity(me.profile?.city ?? '');
    setPreferredLanguage(account.preferredLanguage);
  }, [me, account]);

  if (!me || !account) return null;
  const editable = account.accountType === 'individual';

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const checked: Errors = {};
    if (!firstName.trim()) checked['firstName'] = t('auth.validation.firstNameRequired');
    if (!lastName.trim()) checked['lastName'] = t('auth.validation.lastNameRequired');
    setErrors(checked);
    setFailure(null);
    setSaved(false);
    if (Object.keys(checked).length > 0) return;

    setPending(true);
    try {
      await updateProfile(transport, {
        firstName: firstName.trim(),
        lastName: lastName.trim(),
        preferredLanguage,
        city: city.trim() ? city.trim() : null,
      });
      setSaved(true);
      await session.reload();
    } catch (error) {
      setErrors(serverFieldErrors(error));
      setFailure(authFailure(error));
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="flex flex-col gap-4 rounded-md border border-border bg-surface p-4">
      <div>
        <h2 className="text-lg font-extrabold">{t('auth.account.profile')}</h2>
        <p className="text-sm text-muted">{t('auth.account.profileIntro')}</p>
      </div>
      <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
        <dt className="font-semibold">{t('auth.account.accountType')}</dt>
        <dd>
          {t(
            `auth.account.type${account.accountType[0]?.toUpperCase()}${account.accountType.slice(1)}`,
          )}
        </dd>
        <dt className="font-semibold">{t('auth.account.email')}</dt>
        <dd className="flex flex-wrap items-center gap-2">
          {me.email ? <span dir="ltr">{me.email}</span> : t('auth.account.notSet')}
          {me.email ? (
            <Badge tone={me.emailConfirmed ? 'success' : 'warning'}>
              {me.emailConfirmed ? t('auth.account.verified') : t('auth.account.notVerified')}
            </Badge>
          ) : null}
        </dd>
        <dt className="font-semibold">{t('auth.account.phone')}</dt>
        <dd>{me.phone ? <span dir="ltr">{me.phone}</span> : t('auth.account.notSet')}</dd>
      </dl>

      {saved ? (
        <Alert tone="success" role="status">
          {t('auth.account.profileSaved')}
        </Alert>
      ) : null}
      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}

      {editable ? (
        <form onSubmit={(event) => void submit(event)} noValidate className="flex flex-col gap-4">
          <div className="grid grid-cols-2 gap-3">
            <AuthField
              id={`${baseId}-firstName`}
              label={t('auth.account.firstName')}
              error={errors['firstName']}
            >
              <Input
                id={`${baseId}-firstName`}
                name="firstName"
                autoComplete="given-name"
                value={firstName}
                onChange={(event) => setFirstName(event.target.value)}
                aria-invalid={errors['firstName'] ? true : undefined}
                aria-describedby={errors['firstName'] ? `${baseId}-firstName-error` : undefined}
              />
            </AuthField>
            <AuthField
              id={`${baseId}-lastName`}
              label={t('auth.account.lastName')}
              error={errors['lastName']}
            >
              <Input
                id={`${baseId}-lastName`}
                name="lastName"
                autoComplete="family-name"
                value={lastName}
                onChange={(event) => setLastName(event.target.value)}
                aria-invalid={errors['lastName'] ? true : undefined}
                aria-describedby={errors['lastName'] ? `${baseId}-lastName-error` : undefined}
              />
            </AuthField>
          </div>
          <AuthField id={`${baseId}-city`} label={t('auth.account.city')} error={errors['city']}>
            <Input
              id={`${baseId}-city`}
              name="city"
              autoComplete="address-level2"
              value={city}
              onChange={(event) => setCity(event.target.value)}
              aria-invalid={errors['city'] ? true : undefined}
              aria-describedby={errors['city'] ? `${baseId}-city-error` : undefined}
            />
          </AuthField>
          <AuthField
            id={`${baseId}-preferredLanguage`}
            label={t('auth.account.preferredLanguage')}
            error={errors['preferredLanguage']}
          >
            <Select
              id={`${baseId}-preferredLanguage`}
              name="preferredLanguage"
              value={preferredLanguage}
              onChange={(event) => setPreferredLanguage(event.target.value)}
            >
              <option value="ar">{t('language.ar')}</option>
              <option value="en">{t('language.en')}</option>
              <option value="ru">{t('language.ru')}</option>
            </Select>
          </AuthField>
          <div>
            <Button type="submit" pending={pending}>
              {pending ? t('auth.account.savingProfile') : t('auth.account.saveProfile')}
            </Button>
          </div>
        </form>
      ) : (
        <p className="text-sm text-muted">{t('auth.account.profileReadOnly')}</p>
      )}
    </section>
  );
}

function VerifyEmailSection({ transport }: { transport: Transport }) {
  const { t } = useTranslation();
  const session = useSession();
  const baseId = useId();
  const cooldown = useCooldown();
  const [code, setCode] = useState('');
  const [sent, setSent] = useState(false);
  const [done, setDone] = useState(false);
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [pending, setPending] = useState(false);

  const me = session.status === 'authenticated' ? session.me : null;
  if (!me) return null;

  async function send() {
    setPending(true);
    setFailure(null);
    try {
      await sendEmailVerification(transport);
      setSent(true);
      cooldown.start();
    } catch (error) {
      const kind = authFailure(error);
      setFailure(kind);
      if (kind === 'alreadyVerified') await session.reload();
    } finally {
      setPending(false);
    }
  }

  async function confirm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const problem = codeProblem(code);
    if (problem) {
      setErrors({ code: t(`auth.validation.${problem}`) });
      return;
    }
    setErrors({});
    setFailure(null);
    setPending(true);
    try {
      await confirmEmail(transport, code.trim());
      setDone(true);
      await session.reload();
    } catch (error) {
      setErrors(serverFieldErrors(error));
      const kind = authFailure(error);
      setFailure(kind);
      if (kind === 'alreadyVerified') await session.reload();
    } finally {
      setCode('');
      setPending(false);
    }
  }

  return (
    <section className="flex flex-col gap-4 rounded-md border border-border bg-surface p-4">
      <div>
        <h2 className="text-lg font-extrabold">{t('auth.account.verifyTitle')}</h2>
        <p className="text-sm text-muted">{t('auth.account.verifyIntro')}</p>
      </div>
      {done || me.emailConfirmed ? (
        <Alert tone="success" role="status">
          {t('auth.account.verifyDone')}
        </Alert>
      ) : !me.email ? (
        <p className="text-sm text-muted">{t('auth.account.noEmail')}</p>
      ) : (
        <>
          {sent ? (
            <Alert tone="info" role="status">
              {t('auth.account.verifySent')}
            </Alert>
          ) : null}
          {failure ? (
            <Alert tone="danger" role="alert">
              {t(`auth.failure.${failure}`)}
            </Alert>
          ) : null}
          <form
            onSubmit={(event) => void confirm(event)}
            noValidate
            className="flex flex-col gap-4"
          >
            <AuthField
              id={`${baseId}-code`}
              label={t('auth.account.verifyCode')}
              error={errors['code']}
            >
              <Input
                id={`${baseId}-code`}
                name="code"
                type="text"
                dir="ltr"
                autoComplete="one-time-code"
                inputMode="numeric"
                value={code}
                onChange={(event) => setCode(event.target.value)}
                aria-invalid={errors['code'] ? true : undefined}
                aria-describedby={errors['code'] ? `${baseId}-code-error` : undefined}
              />
            </AuthField>
            <div className="flex flex-wrap gap-2">
              <Button type="submit" pending={pending}>
                {t('auth.account.verifyConfirm')}
              </Button>
              <Button
                variant="secondary"
                disabled={pending || cooldown.remaining > 0}
                onClick={() => void send()}
              >
                {cooldown.remaining > 0
                  ? t('auth.account.verifyResendIn', { seconds: cooldown.remaining })
                  : sent
                    ? t('auth.account.verifyResend')
                    : t('auth.account.verifySend')}
              </Button>
            </div>
          </form>
        </>
      )}
    </section>
  );
}
