import { isApiError, toDataError } from '@souqsharm/api-client';
import { AreaGate } from '@souqsharm/auth';
import {
  Alert,
  Badge,
  Button,
  DataState,
  Dialog,
  DialogContent,
  DialogTrigger,
  Input,
  Label,
  Textarea,
} from '@souqsharm/ui';
import { useMutation, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
import { useId, useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { LANGUAGES, type Translations } from './admin-api';

/** Every Admin screen: staff account + the screen's permission, with the shared denied states. */
export function AdminScreen({
  permission,
  resourceKey,
  children,
}: {
  permission?: string;
  resourceKey: string;
  children: ReactNode;
}) {
  const { t } = useTranslation();
  return (
    <AreaGate accountType="staff" {...(permission ? { permission } : {})} resource={t(resourceKey)}>
      {children}
    </AreaGate>
  );
}

export function PageTitle({ titleKey, introKey }: { titleKey: string; introKey?: string }) {
  const { t } = useTranslation();
  return (
    <div>
      <h1 className="text-xl font-extrabold">{t(titleKey)}</h1>
      {introKey ? <p className="text-sm text-muted">{t(introKey)}</p> : null}
    </div>
  );
}

export type PageInfo = {
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPrevious: boolean;
  hasNext: boolean;
  items: readonly unknown[];
};

export function Pager({ page, onGo }: { page: PageInfo; onGo: (page: number) => void }) {
  const { t } = useTranslation();
  const from = page.items.length === 0 ? 0 : (page.page - 1) * page.pageSize + 1;
  const to = (page.page - 1) * page.pageSize + page.items.length;
  return (
    <nav aria-label={t('admin.common.pagination')} className="flex flex-wrap items-center gap-3">
      <p className="text-sm text-muted">
        {t('admin.common.summary', { from, to, total: page.totalCount })}
      </p>
      <p className="text-sm font-semibold">
        {t('admin.common.page', { page: page.page, pages: Math.max(page.totalPages, 1) })}
      </p>
      <div className="ms-auto flex gap-2">
        <Button
          variant="secondary"
          disabled={!page.hasPrevious}
          onClick={() => onGo(page.page - 1)}
        >
          {t('admin.common.previous')}
        </Button>
        <Button variant="secondary" disabled={!page.hasNext} onClick={() => onGo(page.page + 1)}>
          {t('admin.common.next')}
        </Button>
      </div>
    </nav>
  );
}

const toneByStatus: Record<string, 'success' | 'warning' | 'danger' | 'info' | 'neutral'> = {
  Active: 'success',
  Approved: 'success',
  Delivered: 'success',
  Paid: 'success',
  Draft: 'neutral',
  Pending: 'warning',
  Requested: 'warning',
  OnHold: 'warning',
  Suspended: 'warning',
  Contacted: 'info',
  Shipped: 'info',
  Rejected: 'danger',
  Closed: 'danger',
  Cancelled: 'danger',
  Terminated: 'danger',
};

/** A status badge; unknown values show as the server sent them. */
export function StatusBadge({ status }: { status: string }) {
  const { t, i18n } = useTranslation();
  const key = `admin.status.${status}`;
  const label = i18n.exists(key) ? t(key) : status;
  return <Badge tone={toneByStatus[status] ?? 'neutral'}>{label}</Badge>;
}

/** The shared loading/empty/error shell for one query, in the stores screen's shape. */
export function QueryState<T>({
  query,
  resourceKey,
  permission,
  isEmpty,
  hasActiveFilters,
  onClearFilters,
  children,
}: {
  query: UseQueryResult<T>;
  resourceKey: string;
  permission?: string;
  isEmpty?: (data: T) => boolean;
  hasActiveFilters?: boolean;
  onClearFilters?: () => void;
  children: (data: T) => ReactNode;
}) {
  const { t } = useTranslation();
  const error = query.error
    ? { ...toDataError(query.error), ...(permission ? { permission } : {}) }
    : null;
  return (
    <DataState<T>
      status={query.status}
      data={query.data}
      error={error}
      isFetching={query.isFetching}
      hasActiveFilters={hasActiveFilters ?? false}
      {...(isEmpty ? { isEmpty } : {})}
      resource={t(resourceKey)}
      updatedAt={query.dataUpdatedAt || undefined}
      onRetry={() => void query.refetch()}
      {...(onClearFilters ? { onClearFilters } : {})}
    >
      {children}
    </DataState>
  );
}

export type ActionState = {
  run: (action: () => Promise<unknown>) => Promise<boolean>;
  pending: boolean;
  error: string | null;
  done: boolean;
  clear: () => void;
};

/**
 * One mutation runner per screen: invalidates the given query keys, surfaces the server's
 * message (with field errors) instead of a generic failure, and reports success inline.
 */
export function useAction(invalidateKeys: readonly (readonly unknown[])[]): ActionState {
  const { t } = useTranslation();
  const client = useQueryClient();
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);
  const mutation = useMutation({
    mutationFn: (action: () => Promise<unknown>) => action(),
    onSuccess: async () => {
      setError(null);
      setDone(true);
      for (const key of invalidateKeys) {
        await client.invalidateQueries({ queryKey: key as unknown[] });
      }
    },
    onError: (cause) => {
      setDone(false);
      if (isApiError(cause)) {
        const fields = cause.fieldErrors.map((f) => f.message).filter(Boolean);
        setError(fields.length > 0 ? `${cause.message} ${fields.join(' ')}` : cause.message);
      } else {
        setError(t('errors.request'));
      }
    },
  });
  return {
    run: async (action) => {
      try {
        await mutation.mutateAsync(action);
        return true;
      } catch {
        return false;
      }
    },
    pending: mutation.isPending,
    error,
    done,
    clear: () => {
      setError(null);
      setDone(false);
    },
  };
}

export function ActionFeedback({ action }: { action: ActionState }) {
  const { t } = useTranslation();
  if (action.error) {
    return (
      <Alert tone="danger" role="alert">
        {action.error}
      </Alert>
    );
  }
  if (action.done) {
    return (
      <Alert tone="success" role="status">
        {t('admin.common.done')}
      </Alert>
    );
  }
  return null;
}

/**
 * A destructive or consequential action behind an explicit confirmation. When the endpoint
 * needs a reason, the dialog collects it and refuses to submit empty.
 */
export function ConfirmAction({
  label,
  title,
  description,
  reason,
  danger,
  disabled,
  pending,
  onConfirm,
}: {
  label: string;
  title: string;
  description?: string;
  /** 'required' | 'optional' | undefined: collect a reason/note in the dialog. */
  reason?: 'required' | 'optional';
  danger?: boolean;
  disabled?: boolean;
  pending?: boolean;
  onConfirm: (reason: string) => Promise<boolean>;
}) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);
  const [text, setText] = useState('');
  const reasonId = useId();
  const missing = reason === 'required' && text.trim().length === 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (missing) return;
    if (await onConfirm(text.trim())) {
      setOpen(false);
      setText('');
    }
  }

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        <Button variant={danger ? 'danger' : 'secondary'} disabled={disabled}>
          {label}
        </Button>
      </DialogTrigger>
      <DialogContent
        title={title}
        {...(description ? { description } : {})}
        closeLabel={t('admin.common.close')}
      >
        <form onSubmit={(event) => void submit(event)} className="flex flex-col gap-3">
          {reason ? (
            <div className="flex flex-col gap-1">
              <Label htmlFor={reasonId}>
                {reason === 'required' ? t('admin.common.reason') : t('admin.common.note')}
              </Label>
              <Textarea
                id={reasonId}
                value={text}
                required={reason === 'required'}
                onChange={(event) => setText(event.target.value)}
              />
            </div>
          ) : null}
          <div className="flex flex-wrap justify-end gap-2">
            <Button variant="secondary" onClick={() => setOpen(false)}>
              {t('admin.common.cancel')}
            </Button>
            <Button
              type="submit"
              variant={danger ? 'danger' : 'primary'}
              disabled={missing}
              pending={pending ?? false}
            >
              {label}
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  );
}

/** A labelled text field in a form. */
export function TextField({
  label,
  value,
  onChange,
  required,
  type,
  dir,
  maxLength,
  hint,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
  type?: string;
  dir?: 'ltr' | 'rtl';
  maxLength?: number;
  hint?: string;
}) {
  const id = useId();
  return (
    <div className="flex min-w-48 flex-1 flex-col gap-1">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type={type ?? 'text'}
        value={value}
        required={required}
        {...(dir ? { dir } : {})}
        {...(maxLength ? { maxLength } : {})}
        onChange={(event) => onChange(event.target.value)}
      />
      {hint ? <span className="text-xs text-muted">{hint}</span> : null}
    </div>
  );
}

export function SelectField({
  label,
  value,
  options,
  onChange,
}: {
  label: string;
  value: string;
  options: readonly { value: string; label: string }[];
  onChange: (value: string) => void;
}) {
  const id = useId();
  return (
    <div className="flex w-48 flex-col gap-1">
      <Label htmlFor={id}>{label}</Label>
      <select
        id={id}
        className="min-h-control-touch w-full rounded-md border border-border-strong bg-surface px-3 text-sm md:min-h-control"
        value={value}
        onChange={(event) => onChange(event.target.value)}
      >
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </select>
    </div>
  );
}

/** ar/en/ru name (+ optional description) editor used by every approval that carries translations. */
export function TranslationsFields({
  legend,
  names,
  onNames,
  descriptions,
  onDescriptions,
}: {
  legend: string;
  names: Translations;
  onNames: (value: Translations) => void;
  descriptions?: Translations;
  onDescriptions?: (value: Translations) => void;
}) {
  const { t } = useTranslation();
  return (
    <fieldset className="flex flex-col gap-3 rounded-md border border-border p-3">
      <legend className="px-1 text-sm font-semibold">{legend}</legend>
      {LANGUAGES.map((code) => (
        <div key={code} className="flex flex-wrap gap-3">
          <TextField
            label={t('admin.common.nameIn', { language: t(`language.${code}`) })}
            value={names[code]}
            dir={code === 'ar' ? 'rtl' : 'ltr'}
            onChange={(value) => onNames({ ...names, [code]: value })}
          />
          {descriptions && onDescriptions ? (
            <TextField
              label={t('admin.common.descriptionIn', { language: t(`language.${code}`) })}
              value={descriptions[code]}
              dir={code === 'ar' ? 'rtl' : 'ltr'}
              onChange={(value) => onDescriptions({ ...descriptions, [code]: value })}
            />
          ) : null}
        </div>
      ))}
    </fieldset>
  );
}

export function Card({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="flex flex-col gap-3 rounded-md border border-border bg-surface p-4">
      <h2 className="text-base font-bold">{title}</h2>
      {children}
    </section>
  );
}

export function DetailRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-wrap gap-2 text-sm">
      <span className="w-44 shrink-0 font-semibold text-muted">{label}</span>
      <span className="min-w-0">{children}</span>
    </div>
  );
}
