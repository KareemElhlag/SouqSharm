import { cn } from '../lib/cn';

/**
 * The brand name as text. The official artwork (assets/brand/logo-horizontal.svg and the others in the brand guide)
 * was not supplied, and the logo is never redrawn. When the files arrive this component swaps the text for the
 * artwork and keeps the same accessible name.
 */
export function Wordmark({ className }: { className?: string }) {
  return (
    <span
      className={cn('text-lg font-extrabold tracking-tight text-primary', className)}
      dir="ltr"
      lang="en"
    >
      Souq Sharm
    </span>
  );
}
