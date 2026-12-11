import { ChevronLeft, ChevronRight } from 'lucide-react';
import { cn } from '../lib/cn';
import { Button } from './button';

export type PaginationLabels = {
  /** Names the navigation landmark, for example "Stores pages". */
  navigation: string;
  previous: string;
  next: string;
  /** Receives the current page and the total, already formatted for the language. */
  position: (page: number, totalPages: number) => string;
};

export type PaginationProps = {
  page: number;
  totalPages: number;
  onPageChange: (page: number) => void;
  labels: PaginationLabels;
  className?: string;
};

/** Pages are 1-based, as the API counts them. The chevrons turn around in right-to-left languages. */
export function Pagination({ page, totalPages, onPageChange, labels, className }: PaginationProps) {
  const last = Math.max(totalPages, 1);
  return (
    <nav
      aria-label={labels.navigation}
      className={cn('flex flex-wrap items-center justify-between gap-3', className)}
    >
      <Button
        variant="secondary"
        className="flex-1 sm:flex-none"
        disabled={page <= 1}
        onClick={() => onPageChange(page - 1)}
      >
        <ChevronLeft aria-hidden="true" className="size-4 rtl:rotate-180" />
        {labels.previous}
      </Button>
      <p
        aria-live="polite"
        className="order-first w-full text-center text-sm text-muted sm:order-none sm:w-auto"
      >
        {labels.position(Math.min(page, last), last)}
      </p>
      <Button
        variant="secondary"
        className="flex-1 sm:flex-none"
        disabled={page >= last}
        onClick={() => onPageChange(page + 1)}
      >
        {labels.next}
        <ChevronRight aria-hidden="true" className="size-4 rtl:rotate-180" />
      </Button>
    </nav>
  );
}
