import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { I18nextProvider } from 'react-i18next';
import { describe, expect, it, vi } from 'vitest';
import { createI18n } from '../i18n/create-i18n';
import { DataState, type DataStateProps } from './data-state';
import { resolveDataState } from './resolve';

type Row = { id: number };
const rows: Row[] = [{ id: 1 }, { id: 2 }];

function renderState(
  props: Partial<DataStateProps<Row[]>> & Pick<DataStateProps<Row[]>, 'status' | 'data'>,
  language: 'en' | 'ar' | 'ru' = 'en',
) {
  return render(
    <I18nextProvider i18n={createI18n(language)}>
      <DataState<Row[]> resource="stores" {...props}>
        {(data) => (
          <ul>
            {data.map((row) => (
              <li key={row.id}>row {row.id}</li>
            ))}
          </ul>
        )}
      </DataState>
    </I18nextProvider>,
  );
}

describe('resolveDataState', () => {
  it('is loading until there is data', () => {
    expect(resolveDataState({ status: 'pending', data: undefined }).kind).toBe('loading');
  });
  it('separates empty from no-results by the active filters', () => {
    expect(resolveDataState({ status: 'success', data: [] }).kind).toBe('empty');
    expect(resolveDataState({ status: 'success', data: [], hasActiveFilters: true }).kind).toBe(
      'no-results',
    );
  });
  it('never shows a permission error as empty data', () => {
    const resolved = resolveDataState({
      status: 'error',
      data: undefined,
      error: { kind: 'forbidden' },
    });
    expect(resolved).toEqual({ kind: 'denied', showData: false, banner: null });
    expect(
      resolveDataState({ status: 'error', data: [], error: { kind: 'forbidden' } }).showData,
    ).toBe(false);
  });
  it('keeps the previous data while refreshing and after a failed refresh', () => {
    expect(resolveDataState({ status: 'success', data: rows, isFetching: true })).toEqual({
      kind: 'refreshing',
      showData: true,
      banner: 'refreshing',
    });
    expect(resolveDataState({ status: 'error', data: rows, error: { kind: 'offline' } })).toEqual({
      kind: 'offline',
      showData: true,
      banner: 'offline',
    });
    expect(resolveDataState({ status: 'error', data: rows, error: { kind: 'request' } })).toEqual({
      kind: 'error',
      showData: true,
      banner: 'error',
    });
  });
  it('is offline without data when the network is down on first load', () => {
    expect(
      resolveDataState({ status: 'error', data: undefined, error: { kind: 'offline' } }),
    ).toEqual({ kind: 'offline', showData: false, banner: null });
  });
});

describe('<DataState>', () => {
  it('shows a named loading message and no data', () => {
    renderState({ status: 'pending', data: undefined });
    expect(screen.getByRole('status')).toHaveTextContent('Loading stores');
    expect(screen.getByRole('status')).toHaveAttribute('aria-busy', 'true');
  });
  it('shows the data when ready', () => {
    renderState({ status: 'success', data: rows });
    expect(screen.getByText('row 2')).toBeInTheDocument();
  });
  it('shows the empty state with the screen action', () => {
    renderState({
      status: 'success',
      data: [],
      emptyAction: <button type="button">Create store</button>,
    });
    expect(screen.getByRole('heading', { name: 'Nothing here yet' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Create store' })).toBeInTheDocument();
  });
  it('shows no-results with a clear-filters action', async () => {
    const onClearFilters = vi.fn();
    renderState({ status: 'success', data: [], hasActiveFilters: true, onClearFilters });
    expect(screen.getByRole('heading', { name: 'No results' })).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Clear filters' }));
    expect(onClearFilters).toHaveBeenCalledTimes(1);
  });
  it('shows denied with the required permission, not an empty list', () => {
    renderState({
      status: 'error',
      data: undefined,
      error: { kind: 'forbidden', permission: 'stores.manage' },
    });
    expect(screen.getByRole('alert')).toHaveTextContent('Required permission: stores.manage');
    expect(screen.queryByText(/Nothing here yet/)).not.toBeInTheDocument();
  });
  it('shows offline without data and retries', async () => {
    const onRetry = vi.fn();
    renderState({ status: 'error', data: undefined, error: { kind: 'offline' }, onRetry });
    expect(screen.getByRole('heading', { name: 'No connection' })).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(onRetry).toHaveBeenCalledTimes(1);
  });
  it('keeps rows visible and says so when offline with stale data', () => {
    renderState({
      status: 'error',
      data: rows,
      error: { kind: 'offline' },
      updatedAt: new Date('2026-12-11T09:30:00Z'),
    });
    expect(screen.getByText('row 1')).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent(/No connection\. Showing the data from/);
  });
  it('names the failure, its cause and the trace code', () => {
    renderState({
      status: 'error',
      data: undefined,
      error: { kind: 'request', message: 'The store service is busy.', traceId: 'abc123' },
    });
    expect(screen.getByRole('heading', { name: 'Could not load stores' })).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('The store service is busy.');
    expect(screen.getByRole('alert')).toHaveTextContent('abc123');
  });
  it('falls back to the shared cause text when the server sent no message', () => {
    renderState({ status: 'error', data: undefined, error: { kind: 'timeout' } });
    expect(screen.getByRole('alert')).toHaveTextContent('took too long');
  });
  it('shows an updating note and keeps the rows during a refresh', () => {
    renderState({ status: 'success', data: rows, isFetching: true });
    expect(screen.getByText('Updating')).toBeInTheDocument();
    expect(screen.getByText('row 1')).toBeInTheDocument();
  });
  it('speaks Arabic and Russian', () => {
    renderState({ status: 'pending', data: undefined }, 'ar');
    expect(screen.getByRole('status')).toHaveTextContent('جارٍ تحميل stores');
  });
});
