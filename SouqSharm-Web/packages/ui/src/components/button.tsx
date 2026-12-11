import { Slot } from '@radix-ui/react-slot';
import { cva, type VariantProps } from 'class-variance-authority';
import type { ButtonHTMLAttributes } from 'react';
import { cn } from '../lib/cn';

export const buttonVariants = cva(
  'inline-flex min-h-control-touch items-center justify-center gap-2 rounded-md px-4 text-sm font-semibold transition-colors md:min-h-control disabled:pointer-events-none disabled:opacity-60 motion-reduce:transition-none',
  {
    variants: {
      variant: {
        primary: 'bg-primary text-primary-foreground hover:bg-primary-hover',
        accent: 'bg-accent text-accent-foreground hover:brightness-95',
        secondary: 'border border-border-strong bg-surface text-foreground hover:bg-surface-muted',
        highlight: 'bg-highlight text-on-highlight hover:brightness-95',
        offer: 'bg-offer-solid text-offer-on-solid hover:brightness-95',
        ghost: 'text-foreground hover:bg-surface-muted',
        danger: 'bg-danger-solid text-danger-on-solid hover:brightness-95',
      },
    },
    defaultVariants: { variant: 'primary' },
  },
);

export type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> &
  VariantProps<typeof buttonVariants> & {
    asChild?: boolean;
    /** Shows a pending state: the button stays in place, is disabled and announces it is busy. */
    pending?: boolean;
  };

export function Button({
  className,
  variant,
  asChild = false,
  pending = false,
  disabled,
  type,
  ...props
}: ButtonProps) {
  const Component = asChild ? Slot : 'button';
  return (
    <Component
      className={cn(buttonVariants({ variant }), className)}
      disabled={disabled === true || pending}
      aria-busy={pending || undefined}
      {...(asChild ? {} : { type: type ?? 'button' })}
      {...props}
    />
  );
}
