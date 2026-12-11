'use client';

import type { Transport } from '@souqsharm/api-client';
import { useSession } from '@souqsharm/auth';
import { Alert, Badge, Button, Input } from '@souqsharm/ui';
import { useCallback, useEffect, useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import {
  AuthField,
  authFailure,
  passwordProblem,
  serverFieldErrors,
  type AuthFailure,
} from '../auth/form-helpers';
import {
  changePassword,
  endSession,
  listSessions,
  logoutAll,
  type SessionView,
} from '../auth/identity-api';

type Errors = Partial<Record<string, string>>;

/** Change password: this device stays signed in, every other device is signed out by the backend. */
export function ChangePasswordSection({ transport }: { transport: Transport }) {
  const { t } = useTranslation();
  const baseId = useId();
  const [currentPassword, setCurrentPassword] = useState('');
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
    if (!currentPassword) {
      checked['currentPassword'] = t('auth.validation.currentPasswordRequired');
    }
    const passwordError = passwordProblem(newPassword);
    if (passwordError) checked['newPassword'] = t(`auth.validation.${passwordError}`);
    else if (confirmPassword !== newPassword) {
      checked['confirmPassword'] = t('auth.validation.passwordMismatch');
    }
    setErrors(checked);
    setFailure(null);
    setDone(false);
    if (Object.keys(checked).length > 0) return;

    setPending(true);
    try {
      await changePassword(transport, { currentPassword, newPassword });
      setDone(true);
    } catch (error) {
      setErrors(serverFieldErrors(error));
      setFailure(authFailure(error));
    } finally {
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
      setPending(false);
    }
  }

  const field = (name: string) => ({
    id: `${baseId}-${name}`,
    'aria-invalid': errors[name] ? true : undefined,
    'aria-describedby': errors[name] ? `${baseId}-${name}-error` : undefined,
  });

  return (
    <section className="flex flex-col gap-4 rounded-md border border-border bg-surface p-4">
      <div>
        <h2 className="text-lg font-extrabold">{t('auth.account.changeTitle')}</h2>
        <p className="text-sm text-muted">{t('auth.account.changeIntro')}</p>
      </div>
      {done ? (
        <Alert tone="success" role="status">
          {t('auth.account.changeDone')}
        </Alert>
      ) : null}
      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}
      <form onSubmit={(event) => void submit(event)} noValidate className="flex flex-col gap-4">
        <AuthField
          id={`${baseId}-currentPassword`}
          label={t('auth.account.currentPassword')}
          error={errors['currentPassword']}
        >
          <Input
            {...field('currentPassword')}
            name="currentPassword"
            type="password"
            dir="ltr"
            autoComplete="current-password"
            value={currentPassword}
            onChange={(event) => setCurrentPassword(event.target.value)}
          />
        </AuthField>
        <AuthField
          id={`${baseId}-newPassword`}
          label={t('auth.account.newPassword')}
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
          label={t('auth.account.confirmPassword')}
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
        <div>
          <Button type="submit" pending={pending}>
            {pending ? t('auth.account.changePending') : t('auth.account.changeSubmit')}
          </Button>
        </div>
      </form>
    </section>
  );
}

/**
 * Signed-in devices from GET /identity/sessions. Ending another session takes effect at once (the
 * backend also disconnects its realtime connection); ending this one, or signing out everywhere,
 * clears the cookies and returns to the sign-in page.
 */
export function SessionsSection({
  transport,
  navigate,
}: {
  transport: Transport;
  navigate: (path: string) => void;
}) {
  const { t, i18n } = useTranslation();
  const session = useSession();
  const [sessions, setSessions] = useState<SessionView[] | null>(null);
  const [failure, setFailure] = useState<AuthFailure | null>(null);
  const [pendingId, setPendingId] = useState<string | null>(null);
  const [confirmingAll, setConfirmingAll] = useState(false);

  const load = useCallback(async () => {
    try {
      setSessions(await listSessions(transport));
      setFailure(null);
    } catch (error) {
      setFailure(authFailure(error));
    }
  }, [transport]);

  useEffect(() => {
    void load();
  }, [load]);

  async function end(item: SessionView) {
    if (!window.confirm(t('auth.account.endSessionConfirm'))) return;
    setPendingId(item.id);
    try {
      await endSession(transport, item.id);
      if (item.isCurrent) {
        await session.signOut().catch(() => undefined);
        navigate('/');
        return;
      }
      await load();
    } catch (error) {
      setFailure(authFailure(error));
      await load();
    } finally {
      setPendingId(null);
    }
  }

  async function endAll() {
    setPendingId('all');
    try {
      await logoutAll(transport);
    } catch (error) {
      setFailure(authFailure(error));
      setPendingId(null);
      return;
    }
    await session.signOut().catch(() => undefined);
    navigate('/');
  }

  const format = (value: string) =>
    new Intl.DateTimeFormat(i18n.language, { dateStyle: 'medium', timeStyle: 'short' }).format(
      new Date(value),
    );

  return (
    <section className="flex flex-col gap-4 rounded-md border border-border bg-surface p-4">
      <div>
        <h2 className="text-lg font-extrabold">{t('auth.account.sessionsTitle')}</h2>
        <p className="text-sm text-muted">{t('auth.account.sessionsIntro')}</p>
      </div>
      {failure ? (
        <Alert tone="danger" role="alert">
          {t(`auth.failure.${failure}`)}
        </Alert>
      ) : null}
      {sessions === null && !failure ? (
        <p className="text-sm text-muted">{t('auth.account.loadingSessions')}</p>
      ) : null}
      {sessions ? (
        <ul className="flex flex-col gap-3">
          {sessions.map((item) => (
            <li
              key={item.id}
              className="flex flex-col gap-1 rounded-md border border-border bg-surface p-3 text-sm"
            >
              <div className="flex flex-wrap items-center gap-2">
                <strong>
                  {item.deviceName ?? item.userAgent ?? t('auth.account.unknownDevice')}
                </strong>
                <Badge tone="neutral">
                  {item.clientType === 'mobile'
                    ? t('auth.account.clientMobile')
                    : t('auth.account.clientWeb')}
                </Badge>
                {item.isCurrent ? (
                  <Badge tone="success">{t('auth.account.currentSession')}</Badge>
                ) : null}
              </div>
              <span className="text-muted">
                {t('auth.account.signedInAt')}: {format(item.signedInAt)} ·{' '}
                {t('auth.account.lastSeenAt')}: {format(item.lastSeenAt)} ·{' '}
                {t('auth.account.expiresAt')}: {format(item.expiresAt)}
                {item.ipAddress ? (
                  <>
                    {' · '}
                    <span dir="ltr">{item.ipAddress}</span>
                  </>
                ) : null}
              </span>
              <div>
                <Button
                  variant="secondary"
                  disabled={pendingId !== null}
                  onClick={() => void end(item)}
                >
                  {t('auth.account.endSession')}
                </Button>
              </div>
            </li>
          ))}
        </ul>
      ) : null}
      <div className="flex flex-col gap-2 border-t border-border pt-4">
        <p className="text-sm text-muted">{t('auth.account.logoutAllIntro')}</p>
        {confirmingAll ? (
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-sm font-semibold">{t('auth.account.logoutAllConfirm')}</span>
            <Button variant="danger" disabled={pendingId !== null} onClick={() => void endAll()}>
              {t('auth.account.logoutAll')}
            </Button>
            <Button variant="secondary" onClick={() => setConfirmingAll(false)}>
              {t('auth.account.cancel')}
            </Button>
          </div>
        ) : (
          <div>
            <Button variant="danger" onClick={() => setConfirmingAll(true)}>
              {t('auth.account.logoutAll')}
            </Button>
          </div>
        )}
      </div>
    </section>
  );
}
