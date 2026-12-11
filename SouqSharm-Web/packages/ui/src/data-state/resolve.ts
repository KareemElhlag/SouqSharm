/** What kind of failure the data layer reports. The api-client's ApiError.kind uses the same words. */
export type DataErrorKind =
  'offline' | 'timeout' | 'forbidden' | 'unauthorized' | 'validation' | 'request';

export type DataStateError = {
  readonly kind: DataErrorKind;
  /** Already localised by the server (it follows Accept-Language), when it sent one. */
  readonly message?: string | undefined;
  /** From the X-Trace-Id header or the error body, so support can find the request. */
  readonly traceId?: string | undefined;
  /** For a denied state: the permission the screen needs, for example "stores.manage". */
  readonly permission?: string | undefined;
};

export type DataStateKind =
  'loading' | 'ready' | 'refreshing' | 'empty' | 'no-results' | 'denied' | 'offline' | 'error';

export type DataStateInput<T> = {
  readonly status: 'pending' | 'error' | 'success';
  readonly data: T | undefined;
  readonly error?: DataStateError | null | undefined;
  readonly isFetching?: boolean | undefined;
  readonly hasActiveFilters?: boolean | undefined;
  readonly isEmpty?: ((data: T) => boolean) | undefined;
};

export type DataStateResolution = {
  readonly kind: DataStateKind;
  /** Previous data stays on screen during a refresh or after a failed refresh. */
  readonly showData: boolean;
  /** A banner above the data: the data is shown but the last refresh did not succeed, or is under way. */
  readonly banner: 'refreshing' | 'offline' | 'error' | null;
};

function defaultIsEmpty(data: unknown): boolean {
  return Array.isArray(data) && data.length === 0;
}

/**
 * The one decision table for every list, panel and widget.
 * Permission denied is never shown as empty data, and "no results" (filters active) is never shown as "empty".
 */
export function resolveDataState<T>(input: DataStateInput<T>): DataStateResolution {
  const { status, data, error, isFetching = false, hasActiveFilters = false } = input;
  const hasData = data !== undefined;
  const isEmpty = input.isEmpty ?? defaultIsEmpty;

  if (status === 'error' && error) {
    if (error.kind === 'forbidden') return { kind: 'denied', showData: false, banner: null };
    if (error.kind === 'offline') {
      return hasData
        ? { kind: 'offline', showData: true, banner: 'offline' }
        : { kind: 'offline', showData: false, banner: null };
    }
    return hasData
      ? { kind: 'error', showData: true, banner: 'error' }
      : { kind: 'error', showData: false, banner: null };
  }

  if (!hasData) return { kind: 'loading', showData: false, banner: null };

  if (isEmpty(data)) {
    return { kind: hasActiveFilters ? 'no-results' : 'empty', showData: false, banner: null };
  }

  return isFetching
    ? { kind: 'refreshing', showData: true, banner: 'refreshing' }
    : { kind: 'ready', showData: true, banner: null };
}
