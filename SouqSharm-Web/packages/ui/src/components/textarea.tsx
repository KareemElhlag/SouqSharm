import type { TextareaHTMLAttributes } from 'react';
import { cn } from '../lib/cn';

export function Textarea({ className, ...props }: TextareaHTMLAttributes<HTMLTextAreaElement>) {
  return (
    <textarea
      className={cn(
        'min-h-24 w-full rounded-md border border-border-strong bg-surface px-3 py-2 text-sm text-foreground',
        'placeholder:text-muted aria-[invalid=true]:border-danger-fg disabled:opacity-60',
        className,
      )}
      {...props}
    />
  );
}
