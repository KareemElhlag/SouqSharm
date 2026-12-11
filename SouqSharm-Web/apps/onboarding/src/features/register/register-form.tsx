'use client';

import type { Transport } from '@souqsharm/api-client';
import { useSession } from '@souqsharm/auth';
import { Alert, Button, Checkbox, Input, cn } from '@souqsharm/ui';
import { useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { runtime } from '../../app/runtime';
import {
  AuthField,
  authFailure,
  emailProblem,
  passwordProblem,
  phoneProblem,
  serverFieldErrors,
  type AuthFailure,
} from '../auth/form-helpers';
import { TERMS_VERSION, registerIndividual, registerMerchant } from '../auth/identity-api';

type AccountKind = 'individual' | 'merchant';
type Errors = Partial<Record<string, string>>;

/**
 * Registration for customer and merchant accounts over the existing Identity endpoints. The backend
 * auto-sends the email verification code and does not sign the account in, so on success this form
 * signs in once with the just-entered credentials (cookies set by the API) and opens /account, where
 * the email is confirmed. The password lives only in form state and is cleared after every submit.
 */
export function RegisterForm({
  transport = runtime.transport,
  navigate = (path: string) => window.location.assign(path),
}: {
  transport?: Transport;
  navigate?: (path: string) => void;
}) {
  const { t, i18n } = useTranslation();
  const session = useSession();
  const baseId = useId();
  const [kind, setKind] = useState<AccountKind>('individual');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [acceptTerms, setAcceptTerms] = useState(false);
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [createdButSignedOut, setCreatedButSignedOut] = useState(false);
  const [pending, setPending] = useState(false);

  function validate(): Errors {
    const out: Errors = {};
    if (!firstName.trim()) out['firstName'] = t('auth.validation.firstNameRequired');
    if (!lastName.trim()) out['lastName'] = t('auth.validation.lastNameRequired');
    if (kind === 'individual') {
      const emailError = emailProblem(email);
      if (emailError) out['email'] = t(`auth.validation.${emailError}`);
      const phoneError = phoneProblem(phone);
      if (phoneError) out['phone'] = t(`auth.validation.${phoneError}`);
    } else {
      if (!email.trim() && !phone.trim()) {
        out['email'] = t('auth.validation.contactRequired');
      } else {
        if (email.trim()) {
          const emailError = emailProblem(email);
          if (emailError) out['email'] = t(`auth.validation.${emailError}`);
        }
        if (phone.trim()) {
          const phoneError = phoneProblem(phone);
          if (phoneError) out['phone'] = t(`auth.validation.${phoneError}`);
        }
      }
    }
    const passwordError = passwordProblem(password);
    if (passwordError) out['password'] = t(`auth.validation.${passwordError}`);
    else if (confirmPassword !== password) {
      out['confirmPassword'] = t('auth.validation.passwordMismatch');
    }
    if (!acceptTerms) out['acceptTerms'] = t('auth.validation.termsRequired');
    return out;
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const checked = validate();
    setErrors(checked);
    setFailure(null);
    if (Object.keys(checked).length > 0) return;

    const body = {
      ...(email.trim() ? { email: email.trim() } : {}),
      ...(phone.trim() ? { phone: phone.trim() } : {}),
      password,
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      preferredLanguage: i18n.language,
      acceptTerms: true as const,
      termsVersion: TERMS_VERSION,
    };
    setPending(true);
    try {
      if (kind === 'individual') await registerIndividual(transport, body);
      else await registerMerchant(transport, body);
    } catch (error) {
      setErrors(serverFieldErrors(error));
      setFailure(authFailure(error));
      setPassword('');
      setConfirmPassword('');
      setPending(false);
      return;
    }

    // Created. Sign in once with the credentials just entered so email confirmation can happen on
    // /account; if that fails (for example rate limiting), say so and point at the sign-in page.
    try {
      await session.signIn({ identifier: email.trim() || phone.trim(), password });
      setPassword('');
      setConfirmPassword('');
      navigate('/account');
    } catch {
      setPassword('');
      setConfirmPassword('');
      setCreatedButSignedOut(true);
    } finally {
      setPending(false);
    }
  }

  if (createdButSignedOut) {
    return (
      <div className="mx-auto flex w-full max-w-md flex-col gap-4">
        <h1 className="text-xl font-extrabold">{t('auth.register.createdTitle')}</h1>
        <Alert tone="warning" role="alert">
          {t('auth.register.createdSignInFailed')}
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
      className="mx-auto flex w-full max-w-md flex-col gap-4"
    >
      <h1 className="text-xl font-extrabold">{t('auth.register.title')}</h1>
      <p className="text-sm text-muted">{t('auth.register.intro')}</p>

      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}

      <div
        className="grid grid-cols-2 gap-2"
        role="group"
        aria-label={t('auth.account.accountType')}
      >
        {(['individual', 'merchant'] as const).map((option) => (
          <Button
            key={option}
            variant={kind === option ? 'primary' : 'secondary'}
            aria-pressed={kind === option}
            onClick={() => setKind(option)}
          >
            {t(`auth.register.${option}`)}
          </Button>
        ))}
      </div>
      <p className="text-sm text-muted">{t(`auth.register.${kind}Hint`)}</p>

      <div className="grid grid-cols-2 gap-3">
        <AuthField
          id={`${baseId}-firstName`}
          label={t('auth.register.firstName')}
          error={errors['firstName']}
        >
          <Input
            {...field('firstName')}
            name="firstName"
            autoComplete="given-name"
            value={firstName}
            onChange={(event) => setFirstName(event.target.value)}
          />
        </AuthField>
        <AuthField
          id={`${baseId}-lastName`}
          label={t('auth.register.lastName')}
          error={errors['lastName']}
        >
          <Input
            {...field('lastName')}
            name="lastName"
            autoComplete="family-name"
            value={lastName}
            onChange={(event) => setLastName(event.target.value)}
          />
        </AuthField>
      </div>

      <AuthField
        id={`${baseId}-email`}
        label={t('auth.register.email')}
        hint={kind === 'merchant' ? t('auth.register.contactHint') : undefined}
        error={errors['email']}
      >
        <Input
          {...field('email')}
          name="email"
          type="email"
          dir="ltr"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
        />
      </AuthField>

      <AuthField
        id={`${baseId}-phone`}
        label={t('auth.register.phone')}
        hint={t('auth.register.phoneHint')}
        error={errors['phone']}
      >
        <Input
          {...field('phone')}
          name="phone"
          type="tel"
          dir="ltr"
          autoComplete="tel"
          inputMode="tel"
          value={phone}
          onChange={(event) => setPhone(event.target.value)}
        />
      </AuthField>

      <AuthField
        id={`${baseId}-password`}
        label={t('auth.register.passwordLabel')}
        hint={t('auth.register.passwordHint')}
        error={errors['password']}
      >
        <Input
          {...field('password')}
          name="password"
          type="password"
          dir="ltr"
          autoComplete="new-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </AuthField>

      <AuthField
        id={`${baseId}-confirmPassword`}
        label={t('auth.register.confirmPassword')}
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

      <div className="flex flex-col gap-1">
        <label
          htmlFor={`${baseId}-acceptTerms`}
          className={cn('flex items-start gap-2 text-sm font-semibold')}
        >
          <Checkbox
            id={`${baseId}-acceptTerms`}
            checked={acceptTerms}
            onCheckedChange={(value) => setAcceptTerms(value === true)}
            aria-invalid={errors['acceptTerms'] ? true : undefined}
          />
          {t('auth.register.acceptTerms')}
        </label>
        {errors['acceptTerms'] ? (
          <p className="text-sm text-danger-fg">{errors['acceptTerms']}</p>
        ) : null}
      </div>

      <Button type="submit" pending={pending}>
        {pending ? t('auth.register.pending') : t('auth.register.submit')}
      </Button>
      <a
        href="/"
        className="text-center text-sm font-semibold text-primary underline-offset-4 hover:underline"
      >
        {t('auth.register.haveAccount')}
      </a>
    </form>
  );
}
