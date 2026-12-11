import { LogOut } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '../components/button';

/** The signed-in name and the sign-out action, or a plain "not signed in" note. */
export function AccountBadge({
  name,
  onSignOut,
}: {
  name: string | null;
  onSignOut?: (() => void) | undefined;
}) {
  const { t } = useTranslation();
  if (name === null) {
    return <span className="text-sm text-muted">{t('shell.account.signedOut')}</span>;
  }
  return (
    <div className="flex items-center gap-2">
      <span className="max-w-48 truncate text-sm font-medium" title={name}>
        {name}
      </span>
      {onSignOut ? (
        <Button variant="secondary" onClick={onSignOut}>
          <LogOut aria-hidden="true" className="size-4" />
          {t('shell.account.signOut')}
        </Button>
      ) : null}
    </div>
  );
}
