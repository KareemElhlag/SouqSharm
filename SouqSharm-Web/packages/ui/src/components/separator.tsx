import type { HTMLAttributes } from 'react';
import { cn } from '../lib/cn';

/** A purely visual divider; it is hidden from assistive technology. */
export function Separator({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return <div aria-hidden="true" className={cn('h-px w-full bg-border', className)} {...props} />;
}
