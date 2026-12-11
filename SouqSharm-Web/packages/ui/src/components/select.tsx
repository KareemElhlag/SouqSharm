import { ChevronDown } from 'lucide-react';
import type { SelectHTMLAttributes } from 'react';
import { cn } from '../lib/cn';

/**
 * A native select: it is accessible, works with the phone's own picker and needs no right-to-left code.
 * The label is a separate visible element, as with Input.
 */
export function Select({ className, children, ...props }: SelectHTMLAttributes<HTMLSelectElement>) {
  return (
    <div className="relative w-full">
      <select
        className={cn(
          'min-h-control-touch w-full appearance-none rounded-md border border-border-strong bg-surface ps-3 pe-9 text-sm text-foreground md:min-h-control',
          'aria-[invalid=true]:border-danger-fg disabled:opacity-60',
          className,
        )}
        {...props}
      >
        {children}
      </select>
      <ChevronDown
        aria-hidden="true"
        className="pointer-events-none absolute end-3 top-1/2 size-4 -translate-y-1/2 text-muted"
      />
    </div>
  );
}
