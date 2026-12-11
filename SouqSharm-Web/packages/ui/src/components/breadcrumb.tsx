import { ChevronRight } from 'lucide-react';
import { Fragment, type ReactNode } from 'react';
import { cn } from '../lib/cn';

export type BreadcrumbItem = { label: ReactNode; href?: string };

export type BreadcrumbProps = {
  /** Names the landmark, for example "You are here". */
  label: string;
  items: readonly BreadcrumbItem[];
  className?: string;
};

/** The last item is the current page and is never a link. */
export function Breadcrumb({ label, items, className }: BreadcrumbProps) {
  return (
    <nav aria-label={label} className={className}>
      <ol className="flex flex-wrap items-center gap-1 text-sm text-muted">
        {items.map((item, index) => {
          const isLast = index === items.length - 1;
          return (
            <Fragment key={index}>
              <li className={cn(isLast && 'font-semibold text-foreground')}>
                {isLast || !item.href ? (
                  <span aria-current={isLast ? 'page' : undefined}>{item.label}</span>
                ) : (
                  <a className="rounded-sm underline-offset-2 hover:underline" href={item.href}>
                    {item.label}
                  </a>
                )}
              </li>
              {isLast ? null : (
                <li aria-hidden="true" className="flex">
                  <ChevronRight className="size-4 rtl:rotate-180" />
                </li>
              )}
            </Fragment>
          );
        })}
      </ol>
    </nav>
  );
}
