import { isApiError, toDataError } from '@souqsharm/api-client';
import { AreaGate } from '@souqsharm/auth';
import {
  Alert,
  Badge,
  Button,
  Checkbox,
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

/**
 * Every Vendor screen: a merchant account only. Ownership is the API's job — the store
 * always comes from the account link, never from the address — this gate only keeps the
 * wrong account type out of the shell.
 */
export function VendorScreen({
  resourceKey,
  children,
}: {
  resourceKey: string;
  children: ReactNode;
}) {
  const { t } = useTranslation();
  return (
    <AreaGate accountType="merchant" resource={t(resourceKey)}>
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
    <nav aria-label={t('vendor.common.pagination')} className="flex flex-wrap items-center gap-3">
      <p className="text-sm text-muted">
        {t('vendor.common.summary', { from, to, total: page.totalCount })}
      </p>
      <p className="text-sm font-semibold">
        {t('vendor.common.page', { page: page.page, pages: Math.max(page.totalPages, 1) })}
      </p>
      <div className="ms-auto flex gap-2">
        <Button
          variant="secondary"
          disabled={!page.hasPrevious}
          onClick={() => onGo(page.page - 1)}
        >
          {t('vendor.common.previous')}
        </Button>
        <Button variant="secondary" disabled={!page.hasNext} onClick={() => onGo(page.page + 1)}>
          {t('vendor.common.next')}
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
  Archived: 'neutral',
  Pending: 'warning',
  Requested: 'warning',
  OnHold: 'warning',
  Suspended: 'warning',
  Contacted: 'info',
  Shipped: 'info',
  Rejected: 'danger',
  Closed: 'danger',
  Cancelled: 'danger',
};

/** A status badge; unknown values show as the server sent them. */
export function StatusBadge({ status }: { status: string }) {
  const { t, i18n } = useTranslation();
  const key = `vendor.status.${status}`;
  const label = i18n.exists(key) ? t(key) : status;
  return <Badge tone={toneByStatus[status] ?? 'neutral'}>{label}</Badge>;
}

/** The shared loading/empty/error shell for one query, in the Admin screens' shape. */
export function QueryState<T>({
  query,
  resourceKey,
  isEmpty,
  hasActiveFilters,
  onClearFilters,
  children,
}: {
  query: UseQueryResult<T>;
  resourceKey: string;
  isEmpty?: (data: T) => boolean;
  hasActiveFilters?: boolean;
  onClearFilters?: () => void;
  children: (data: T) => ReactNode;
}) {
  const { t } = useTranslation();
  const error = query.error ? toDataError(query.error) : null;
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
        {t('vendor.common.done')}
      </Alert>
    );
  }
  return null;
}

/** A destructive or consequential action behind an explicit confirmation. */
export function ConfirmAction({
  label,
  title,
  description,
  danger,
  disabled,
  pending,
  onConfirm,
}: {
  label: string;
  title: string;
  description?: string;
  danger?: boolean;
  disabled?: boolean;
  pending?: boolean;
  onConfirm: () => Promise<boolean>;
}) {
  const { t } = useTranslation();
  const [open, setOpen] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (await onConfirm()) setOpen(false);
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
        closeLabel={t('vendor.common.close')}
      >
        <form onSubmit={(event) => void submit(event)} className="flex flex-col gap-3">
          <div className="flex flex-wrap justify-end gap-2">
            <Button variant="secondary" onClick={() => setOpen(false)}>
              {t('vendor.common.cancel')}
            </Button>
            <Button
              type="submit"
              variant={danger ? 'danger' : 'primary'}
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
  step,
  min,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
  type?: string;
  dir?: 'ltr' | 'rtl';
  maxLength?: number;
  hint?: string;
  step?: string;
  min?: string;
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
        {...(step ? { step } : {})}
        {...(min ? { min } : {})}
        onChange={(event) => onChange(event.target.value)}
      />
      {hint ? <span className="text-xs text-muted">{hint}</span> : null}
    </div>
  );
}

export function TextAreaField({
  label,
  value,
  onChange,
  hint,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  hint?: string;
}) {
  const id = useId();
  return (
    <div className="flex min-w-64 flex-1 flex-col gap-1">
      <Label htmlFor={id}>{label}</Label>
      <Textarea id={id} value={value} onChange={(event) => onChange(event.target.value)} />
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
    <div className="flex w-56 flex-col gap-1">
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

export function CheckboxField({
  label,
  checked,
  onChange,
}: {
  label: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
}) {
  return (
    <label className="flex items-center gap-2 text-sm font-semibold">
      <Checkbox checked={checked} onCheckedChange={(value) => onChange(value === true)} />
      {label}
    </label>
  );
}

/** A labelled file picker; the chosen file goes to the API as multipart FormData. */
export function FileField({
  label,
  accept,
  hint,
  onChange,
}: {
  label: string;
  accept: string;
  hint?: string;
  onChange: (file: File | null) => void;
}) {
  const id = useId();
  return (
    <div className="flex min-w-56 flex-1 flex-col gap-1">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type="file"
        accept={accept}
        onChange={(event) => onChange(event.target.files?.[0] ?? null)}
      />
      {hint ? <span className="text-xs text-muted">{hint}</span> : null}
    </div>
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

/** The rejection reason, shown wherever the API returns one — never invented client-side. */
export function RejectionReason({ reason }: { reason: string | null | undefined }) {
  const { t } = useTranslation();
  if (!reason) return null;
  return (
    <Alert tone="danger" role="alert">
      {t('vendor.common.rejectionReason')}: {reason}
    </Alert>
  );
}
