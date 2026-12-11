import { Button, DataState, StatusPanel } from '@souqsharm/ui';
import { Ban, LogIn, ServerCrash } from 'lucide-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { PermissionGate, useSession } from './react';
import type { AccountType } from './schemas';

/**
 * A dashboard area for one account type (and optionally one staff permission). Every way of not seeing the content
 * has its own message: still reading, signed out, wrong account type, missing permission, and a failed session read.
 * The sign-in itself belongs to the Next.js onboarding app at "/"; this only points there.
 */
export function AreaGate({
  accountType,
  permission,
  resource,
  signInHref = '/',
  children,
}: {
  accountType: AccountType;
  permission?: string;
  /** Already translated name of what is being opened, used in the loading line. */
  resource: string;
  signInHref?: string;
  children: ReactNode;
}) {
  const { t } = useTranslation();
  const session = useSession();

  return (
    <PermissionGate
      accountType={accountType}
      {...(permission ? { permission } : {})}
      loading={
        <DataState<never> status="pending" data={undefined} resource={resource}>
          {() => null}
        </DataState>
      }
      signedOut={
        <StatusPanel
          role="alert"
          icon={<LogIn className="size-8" />}
          title={t('shell.session.signedOut.title')}
          actions={
            <Button asChild>
              <a href={signInHref}>{t('shell.session.signedOut.action')}</a>
            </Button>
          }
        >
          {t('shell.session.signedOut.description')}
        </StatusPanel>
      }
      failed={
        <StatusPanel
          role="alert"
          icon={<ServerCrash className="size-8" />}
          title={t('shell.session.failed.title')}
          actions={
            <Button variant="secondary" onClick={() => void session.reload()}>
              {t('shell.session.failed.action')}
            </Button>
          }
        >
          {t('shell.session.failed.description')}
        </StatusPanel>
      }
      denied={
        permission &&
        session.status === 'authenticated' &&
        session.account.accountType === accountType ? (
          <DataState<never>
            status="error"
            data={undefined}
            error={{ kind: 'forbidden', permission }}
            resource={resource}
          >
            {() => null}
          </DataState>
        ) : (
          <StatusPanel
            role="alert"
            icon={<Ban className="size-8" />}
            title={t('shell.session.wrongArea.title')}
          >
            {t('shell.session.wrongArea.description')}
          </StatusPanel>
        )
      }
    >
      {children}
    </PermissionGate>
  );
}
