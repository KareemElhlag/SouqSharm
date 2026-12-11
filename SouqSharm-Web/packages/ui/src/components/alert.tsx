import { AlertTriangle, CircleCheck, Info, WifiOff } from 'lucide-react';
import { cva, type VariantProps } from 'class-variance-authority';
import type { HTMLAttributes, ReactNode } from 'react';
import { cn } from '../lib/cn';

const alertVariants = cva('flex items-start gap-3 rounded-md border px-3 py-2 text-sm', {
  variants: {
    tone: {
      info: 'border-info-fg bg-info-bg text-info-fg',
      success: 'border-success-fg bg-success-bg text-success-fg',
      warning: 'border-warning-fg bg-warning-bg text-warning-fg',
      danger: 'border-danger-fg bg-danger-bg text-danger-fg',
    },
  },
  defaultVariants: { tone: 'info' },
});

const icons = {
  info: Info,
  success: CircleCheck,
  warning: AlertTriangle,
  danger: AlertTriangle,
} as const;

export type AlertProps = Omit<HTMLAttributes<HTMLDivElement>, 'title'> &
  VariantProps<typeof alertVariants> & {
    title?: ReactNode;
    /** Use the offline icon instead of the tone's default. */
    offline?: boolean;
    actions?: ReactNode;
  };

export function Alert({
  className,
  tone = 'info',
  title,
  offline = false,
  actions,
  children,
  ...props
}: AlertProps) {
  const Icon = offline ? WifiOff : icons[tone ?? 'info'];
  return (
    <div className={cn(alertVariants({ tone }), className)} {...props}>
      <Icon aria-hidden="true" className="mt-0.5 size-4 shrink-0" />
      <div className="min-w-0 flex-1">
        {title ? <p className="font-semibold">{title}</p> : null}
        <div>{children}</div>
      </div>
      {actions ? <div className="shrink-0">{actions}</div> : null}
    </div>
  );
}
