import * as Dialog from '@radix-ui/react-dialog';
import { Menu, X } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Button } from '../components/button';
import { LanguageSwitch } from './language-switch';
import { Wordmark } from './wordmark';

export type AppShellProps = {
  /** Already translated name of the area, for example "Staff dashboard". */
  readonly areaTitle: string;
  /** The navigation links. Rendered in the sidebar from 768px and in a drawer below it. */
  readonly navigation?: ReactNode;
  /** The signed-in account, or a sign-in prompt. */
  readonly account?: ReactNode;
  readonly children: ReactNode;
};

/**
 * Header, collapsible sidebar and content region shared by both dashboards. No bottom navigation: below 768px the
 * sidebar becomes a drawer opened by a button that carries a visible text label.
 */
export function AppShell({ areaTitle, navigation, account, children }: AppShellProps) {
  const { t } = useTranslation();
  const [drawerOpen, setDrawerOpen] = useState(false);

  return (
    <div className="flex min-h-dvh flex-col bg-background text-foreground">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:absolute focus:start-2 focus:top-2 focus:z-10 focus:rounded-md focus:bg-primary focus:px-3 focus:py-2 focus:text-primary-foreground"
      >
        {t('nav.skipToContent')}
      </a>

      <header className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b border-border bg-surface px-4 py-2">
        {navigation ? (
          <Dialog.Root open={drawerOpen} onOpenChange={setDrawerOpen}>
            <Dialog.Trigger asChild>
              <Button variant="secondary" className="md:hidden">
                <Menu aria-hidden="true" className="size-4" />
                {t('nav.openMenu')}
              </Button>
            </Dialog.Trigger>
            <Dialog.Portal>
              <Dialog.Overlay className="fixed inset-0 z-20 bg-foreground/40" />
              <Dialog.Content
                aria-describedby={undefined}
                className="fixed inset-y-0 start-0 z-30 flex w-72 max-w-[85vw] flex-col gap-4 bg-surface p-4 shadow-lg"
              >
                <div className="flex items-center justify-between">
                  <Dialog.Title className="text-sm font-semibold">{areaTitle}</Dialog.Title>
                  <Dialog.Close asChild>
                    <Button variant="ghost" aria-label={t('nav.closeMenu')}>
                      <X aria-hidden="true" className="size-4" />
                    </Button>
                  </Dialog.Close>
                </div>
                <nav aria-label={t('nav.main')} onClick={() => setDrawerOpen(false)}>
                  {navigation}
                </nav>
              </Dialog.Content>
            </Dialog.Portal>
          </Dialog.Root>
        ) : null}

        <Wordmark />
        <p className="text-sm font-semibold text-muted">{areaTitle}</p>

        <div className="ms-auto flex flex-wrap items-center gap-3">
          <LanguageSwitch />
          {account}
        </div>
      </header>

      <div className="flex min-h-0 flex-1">
        {navigation ? (
          <nav
            aria-label={t('nav.main')}
            className="hidden w-60 shrink-0 border-e border-border bg-surface p-3 md:block"
          >
            {navigation}
          </nav>
        ) : null}
        <main id="main" tabIndex={-1} className="min-w-0 flex-1 p-4 md:p-6">
          {children}
        </main>
      </div>
    </div>
  );
}
