import { FileSearch, Inbox, Lock, WifiOff, TriangleAlert, LoaderCircle } from 'lucide-react';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '../components/alert';
import { Button } from '../components/button';
import { Skeleton } from '../components/skeleton';
import { StatusPanel as Panel } from './status-panel';
import { resolveDataState, type DataStateError, type DataStateInput } from './resolve';

/** Screen-specific text and actions. Anything not given falls back to the shared wording in the active language. */
export type DataStateLabels = {
  readonly emptyTitle?: string;
  readonly emptyDescription?: string;
  readonly noResultsTitle?: string;
  readonly noResultsDescription?: string;
  readonly deniedDescription?: string;
};

export type DataStateProps<T> = DataStateInput<T> & {
  /** The thing being loaded, already translated and in the right form for the sentence: "stores", "المتاجر". */
  readonly resource: string;
  readonly labels?: DataStateLabels;
  /** The action that fills an empty list (for example "Create store"), only when the role may do it. */
  readonly emptyAction?: ReactNode;
  readonly onRetry?: () => void;
  readonly onClearFilters?: () => void;
  /** When the data on screen was fetched, for the "showing data from" banner. */
  readonly updatedAt?: Date | number | undefined;
  /** How many skeleton rows to show while loading. */
  readonly skeletonRows?: number;
  readonly children: (data: T) => ReactNode;
};

function formatTime(value: Date | number | undefined, language: string): string {
  if (value === undefined) return '';
  return new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'short' }).format(
    value,
  );
}

function errorText(error: DataStateError, fallback: string): string {
  return error.message ?? fallback;
}

/**
 * One loading / empty / no-results / denied / offline / error / refreshing contract for every list and widget.
 * It does not fetch. Pass it the state of the query and render the data in `children`.
 */
export function DataState<T>(props: DataStateProps<T>) {
  const { t, i18n } = useTranslation();
  const {
    resource,
    labels,
    emptyAction,
    onRetry,
    onClearFilters,
    updatedAt,
    skeletonRows = 5,
    children,
    data,
    error,
  } = props;
  const resolution = resolveDataState(props);
  const time = formatTime(updatedAt, i18n.language);

  const retry = onRetry ? (
    <Button variant="secondary" onClick={onRetry}>
      {t('state.retry')}
    </Button>
  ) : null;

  switch (resolution.kind) {
    case 'loading':
      return (
        <div role="status" aria-busy="true" className="flex flex-col gap-2">
          <p className="text-sm text-muted">{t('state.loading', { resource })}</p>
          {Array.from({ length: skeletonRows }, (_, index) => (
            <Skeleton key={index} className="h-10 w-full" />
          ))}
        </div>
      );

    case 'empty':
      return (
        <Panel
          icon={<Inbox className="size-8" />}
          title={labels?.emptyTitle ?? t('state.empty.title')}
          actions={emptyAction}
        >
          {labels?.emptyDescription ?? t('state.empty.description')}
        </Panel>
      );

    case 'no-results':
      return (
        <Panel
          icon={<FileSearch className="size-8" />}
          title={labels?.noResultsTitle ?? t('state.noResults.title')}
          actions={
            onClearFilters ? (
              <Button variant="secondary" onClick={onClearFilters}>
                {t('state.clearFilters')}
              </Button>
            ) : null
          }
        >
          {labels?.noResultsDescription ?? t('state.noResults.description')}
        </Panel>
      );

    case 'denied':
      return (
        <Panel role="alert" icon={<Lock className="size-8" />} title={t('state.denied.title')}>
          <p>{labels?.deniedDescription ?? t('state.denied.description')}</p>
          {error?.permission ? (
            <p className="mt-2 font-medium text-foreground">
              {t('state.denied.permission', { permission: error.permission })}
            </p>
          ) : null}
        </Panel>
      );

    case 'offline':
      if (resolution.showData && data !== undefined) {
        return (
          <div className="flex flex-col gap-3">
            <Alert tone="warning" offline role="status" actions={retry}>
              {t('state.offline.stale', { time })}
            </Alert>
            {children(data)}
          </div>
        );
      }
      return (
        <Panel
          role="alert"
          icon={<WifiOff className="size-8" />}
          title={t('state.offline.title')}
          actions={retry}
        >
          {t('state.offline.description')}
        </Panel>
      );

    case 'error': {
      const detail = error ? errorText(error, t(`errors.${error.kind}`)) : t('errors.request');
      const next = error?.traceId
        ? t('state.error.next', { traceId: error.traceId })
        : t('state.error.nextNoCode');
      if (resolution.showData && data !== undefined) {
        return (
          <div className="flex flex-col gap-3">
            <Alert
              tone="danger"
              role="alert"
              actions={retry}
              title={t('state.error.stale', { resource, time })}
            >
              {detail} {next}
            </Alert>
            {children(data)}
          </div>
        );
      }
      return (
        <Panel
          role="alert"
          icon={<TriangleAlert className="size-8" />}
          title={t('state.error.title', { resource })}
          actions={retry}
        >
          <p>{detail}</p>
          <p className="mt-2">{next}</p>
        </Panel>
      );
    }

    case 'refreshing':
      return (
        <div className="flex flex-col gap-3">
          <p
            role="status"
            aria-live="polite"
            className="flex items-center gap-2 text-xs text-muted"
          >
            <LoaderCircle
              aria-hidden="true"
              className="size-3 animate-spin motion-reduce:animate-none"
            />
            {t('state.updating')}
          </p>
          {data !== undefined ? children(data) : null}
        </div>
      );

    case 'ready':
      return data !== undefined ? <>{children(data)}</> : null;
  }
}
