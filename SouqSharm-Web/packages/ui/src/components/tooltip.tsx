import * as TooltipPrimitive from '@radix-ui/react-tooltip';
import type { ComponentProps } from 'react';
import { cn } from '../lib/cn';

/** A tooltip repeats a short name; it never carries the only copy of information, because phones have no hover. */
export const TooltipProvider = TooltipPrimitive.Provider;
export const Tooltip = TooltipPrimitive.Root;
export const TooltipTrigger = TooltipPrimitive.Trigger;

export function TooltipContent({
  className,
  sideOffset = 6,
  ...props
}: ComponentProps<typeof TooltipPrimitive.Content>) {
  return (
    <TooltipPrimitive.Portal>
      <TooltipPrimitive.Content
        sideOffset={sideOffset}
        className={cn(
          'z-(--ss-layer-floating) rounded-md bg-navy-deep px-3 py-1.5 text-xs text-on-navy shadow-raised',
          className,
        )}
        {...props}
      />
    </TooltipPrimitive.Portal>
  );
}
