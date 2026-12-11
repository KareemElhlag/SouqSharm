import type { ReactNode } from 'react';

/** A titled message with an icon and optional actions: the shape every non-data state shares. */
export function StatusPanel({
  icon,
  title,
  children,
  actions,
  role,
}: {
  icon: ReactNode;
  title: string;
  children?: ReactNode;
  actions?: ReactNode;
  role?: 'status' | 'alert';
}) {
  return (
    <div
      role={role}
      className="flex flex-col items-center gap-3 rounded-lg border border-border bg-surface px-6 py-10 text-center"
    >
      <span aria-hidden="true" className="text-muted">
        {icon}
      </span>
      <h2 className="text-base font-semibold text-foreground">{title}</h2>
      {children ? <div className="max-w-prose text-sm text-muted">{children}</div> : null}
      {actions ? <div className="mt-1 flex flex-wrap justify-center gap-2">{actions}</div> : null}
    </div>
  );
}
