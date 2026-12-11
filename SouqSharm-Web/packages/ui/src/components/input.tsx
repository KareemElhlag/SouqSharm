import type { InputHTMLAttributes } from 'react';
import { cn } from '../lib/cn';

/** The label is a separate visible element in the form; a placeholder never replaces it. */
export function Input({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return (
    <input
      className={cn(
        'min-h-control-touch w-full rounded-md border border-border-strong bg-surface px-3 text-sm text-foreground md:min-h-control',
        'placeholder:text-muted aria-[invalid=true]:border-danger-fg disabled:opacity-60',
        className,
      )}
      {...props}
    />
  );
}
