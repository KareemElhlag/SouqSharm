import { toDataError } from '@souqsharm/api-client';
import { AreaGate } from '@souqsharm/auth';
import { Badge, Button, DataState, Input } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  SEARCH_MAX,
  fetchStores,
  filtersFromParams,
  hasActiveFilters,
  noFilters,
  paramsFromFilters,
  storeName,
  storeStatuses,
  storesQueryKey,
  type StoreFilters,
  type StoreListItem,
  type StorePage,
} from './stores-api';
import { localizedName } from '../shared/admin-api';
import { ActionFeedback, Card, SelectField, TextField, useAction } from '../shared/ui';
import { createdStoreSchema, fetchStoreCategories } from './stores-api';

const statusTone = {
  Draft: 'neutral',
  Active: 'success',
  Suspended: 'warning',
  Closed: 'danger',
} as const;

export const STORES_PERMISSION = 'stores.manage';

export function StoresScreen() {
  const { t } = useTranslation();
  return (
    <AreaGate accountType="staff" permission={STORES_PERMISSION} resource={t('stores.resource')}>
      <StoresList />
    </AreaGate>
  );
}

function StoresList() {
  const { t, i18n } = useTranslation();
  const [params, setParams] = useSearchParams();
  const filters = filtersFromParams(params);
  const api = useApi();

  const query = useQuery({
    queryKey: storesQueryKey(filters),
    queryFn: ({ signal }) => fetchStores(api, filters, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: StoreFilters) {
    setParams(paramsFromFilters(next));
  }

  const error = query.error ? { ...toDataError(query.error), permission: STORES_PERMISSION } : null;

  return (
    <section aria-labelledby="stores-title" className="flex flex-col gap-4">
      <div>
        <h1 id="stores-title" className="text-xl font-extrabold">
          {t('stores.title')}
        </h1>
        <p className="text-sm text-muted">{t('stores.intro')}</p>
        <p className="mt-1 flex flex-wrap gap-3 text-sm font-semibold">
          <Link to="/stores/review" className="text-primary underline">
            {t('admin.storeDetail.reviewQueue')}
          </Link>
          <Link to="/store-categories" className="text-primary underline">
            {t('admin.storeCategories.title')}
          </Link>
        </p>
      </div>
      <CreateStoreForm />

      <FilterBar key={params.toString()} filters={filters} onApply={apply} />

      <DataState<StorePage>
        status={query.status}
        data={query.data}
        error={error}
        isFetching={query.isFetching}
        hasActiveFilters={hasActiveFilters(filters)}
        isEmpty={(page) => page.items.length === 0}
        resource={t('stores.resource')}
        updatedAt={query.dataUpdatedAt || undefined}
        labels={{
          emptyTitle: t('stores.emptyTitle'),
          emptyDescription: t('stores.emptyDescription'),
        }}
        onRetry={() => void query.refetch()}
        onClearFilters={() => apply(noFilters)}
      >
        {(page) => (
          <>
            <StoresTable items={page.items} language={i18n.language} />
            <Pager page={page} onGo={(next) => apply({ ...filters, page: next })} />
          </>
        )}
      </DataState>
    </section>
  );
}

function FilterBar({
  filters,
  onApply,
}: {
  filters: StoreFilters;
  onApply: (next: StoreFilters) => void;
}) {
  const { t } = useTranslation();
  const ids = { search: useId(), number: useId(), status: useId(), hint: useId() };
  const [draft, setDraft] = useState(filters);

  function submit(event: FormEvent) {
    event.preventDefault();
    onApply({
      status: draft.status,
      search: draft.search.trim().slice(0, SEARCH_MAX),
      number: draft.number.trim(),
      page: 1,
    });
  }

  return (
    <form
      onSubmit={submit}
      role="search"
      className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
    >
      <div className="flex min-w-48 flex-1 flex-col gap-1">
        <label htmlFor={ids.search} className="text-sm font-semibold">
          {t('stores.search')}
        </label>
        <Input
          id={ids.search}
          type="search"
          maxLength={SEARCH_MAX}
          aria-describedby={ids.hint}
          value={draft.search}
          onChange={(event) => setDraft({ ...draft, search: event.target.value })}
        />
        <span id={ids.hint} className="text-xs text-muted">
          {t('stores.searchHint')}
        </span>
      </div>
      <div className="flex w-40 flex-col gap-1">
        <label htmlFor={ids.number} className="text-sm font-semibold">
          {t('stores.numberLabel')}
        </label>
        <Input
          id={ids.number}
          dir="ltr"
          placeholder="SS-100001"
          value={draft.number}
          onChange={(event) => setDraft({ ...draft, number: event.target.value })}
        />
      </div>
      <div className="flex w-44 flex-col gap-1">
        <label htmlFor={ids.status} className="text-sm font-semibold">
          {t('stores.status')}
        </label>
        <select
          id={ids.status}
          className="min-h-control-touch w-full rounded-md border border-border-strong bg-surface px-3 text-sm md:min-h-control"
          value={draft.status ?? ''}
          onChange={(event) => {
            const value = event.target.value;
            setDraft({
              ...draft,
              status: (storeStatuses as readonly string[]).includes(value)
                ? (value as StoreFilters['status'])
                : null,
            });
          }}
        >
          <option value="">{t('stores.allStatuses')}</option>
          {storeStatuses.map((status) => (
            <option key={status} value={status}>
              {t(`stores.statusName.${status}`)}
            </option>
          ))}
        </select>
      </div>
      <Button type="submit">{t('stores.apply')}</Button>
    </form>
  );
}

function StoresTable({ items, language }: { items: readonly StoreListItem[]; language: string }) {
  const { t } = useTranslation();
  const date = new Intl.DateTimeFormat(language, { dateStyle: 'medium', numberingSystem: 'latn' });
  return (
    <div className="overflow-x-auto rounded-md border border-border">
      <table className="w-full text-start text-sm">
        <caption className="sr-only">{t('stores.title')}</caption>
        <thead className="bg-surface-muted">
          <tr>
            {(['number', 'name', 'status', 'review', 'created'] as const).map((column) => (
              <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                {t(`stores.columns.${column}`)}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {items.map((item) => {
            const name = storeName(item.name, language);
            const known = item.status in statusTone;
            return (
              <tr key={item.id} className="border-t border-border">
                <td className="px-3 py-2" dir="ltr">
                  <Link
                    to={`/stores/${item.id}`}
                    className="font-mono font-semibold text-primary underline"
                  >
                    {item.number}
                  </Link>
                </td>
                <td className="px-3 py-2">
                  {name ?? <span className="text-muted">{t('stores.noName')}</span>}
                </td>
                <td className="px-3 py-2">
                  <Badge
                    tone={known ? statusTone[item.status as keyof typeof statusTone] : 'neutral'}
                  >
                    {known ? t(`stores.statusName.${item.status}`) : item.status}
                  </Badge>
                </td>
                <td className="px-3 py-2">
                  {item.hasPendingEdit || item.pendingMedia > 0 ? (
                    <span className="flex flex-wrap gap-1">
                      {item.hasPendingEdit ? (
                        <Badge tone="warning">{t('stores.pendingEdit')}</Badge>
                      ) : null}
                      {item.pendingMedia > 0 ? (
                        <Badge tone="warning">
                          {t('stores.pendingMedia', { count: item.pendingMedia })}
                        </Badge>
                      ) : null}
                    </span>
                  ) : (
                    <span className="text-muted">{t('stores.nothingWaiting')}</span>
                  )}
                </td>
                <td className="px-3 py-2">
                  <time dateTime={item.createdAtUtc}>
                    {date.format(new Date(item.createdAtUtc))}
                  </time>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

function Pager({ page, onGo }: { page: StorePage; onGo: (page: number) => void }) {
  const { t } = useTranslation();
  const from = (page.page - 1) * page.pageSize + 1;
  const to = from + page.items.length - 1;
  return (
    <nav aria-label={t('stores.pagination')} className="flex flex-wrap items-center gap-3">
      <p className="text-sm text-muted">
        {t('stores.summary', { from, to, total: page.totalCount })}
      </p>
      <p className="text-sm font-semibold">
        {t('stores.page', { page: page.page, pages: page.totalPages })}
      </p>
      <div className="ms-auto flex gap-2">
        <Button
          variant="secondary"
          disabled={!page.hasPrevious}
          onClick={() => onGo(page.page - 1)}
        >
          {t('stores.previous')}
        </Button>
        <Button variant="secondary" disabled={!page.hasNext} onClick={() => onGo(page.page + 1)}>
          {t('stores.next')}
        </Button>
      </div>
    </nav>
  );
}

/** POST /api/admin/stores: a Draft store whose first profile waits for approval. */
function CreateStoreForm() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'stores']]);
  const categories = useQuery({
    queryKey: ['admin', 'store-categories'],
    queryFn: ({ signal }) => fetchStoreCategories(api, signal),
  });
  const [categoryId, setCategoryId] = useState('');
  const [currency, setCurrency] = useState('EGP');
  const [sourceLanguage, setSourceLanguage] = useState('ar');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [created, setCreated] = useState<string | null>(null);
  const effectiveCategory = categoryId || categories.data?.[0]?.id || '';

  return (
    <Card title={t('admin.storeDetail.createStore')}>
      <ActionFeedback action={action} />
      {created ? (
        <p className="text-sm">
          {t('admin.storeDetail.createdStore')}{' '}
          <Link to={`/stores/${created}`} className="font-semibold text-primary underline">
            {t('admin.storeDetail.openStore')}
          </Link>
        </p>
      ) : null}
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void (async () => {
            const ok = await action.run(async () => {
              const store = await api.post('/admin/stores', {
                body: {
                  categoryId: effectiveCategory,
                  currency: currency.trim().toUpperCase(),
                  sourceLanguage,
                  name: name.trim(),
                  description: description.trim() || null,
                },
                schema: createdStoreSchema,
              });
              setCreated(store.storeId);
            });
            if (ok) {
              setName('');
              setDescription('');
            }
          })();
        }}
      >
        <SelectField
          label={t('admin.storeDetail.category')}
          value={effectiveCategory}
          options={(categories.data ?? []).map((category) => ({
            value: category.id,
            label: localizedName(category.name, i18n.language) ?? category.slug,
          }))}
          onChange={setCategoryId}
        />
        <TextField
          label={t('admin.common.currency')}
          value={currency}
          onChange={setCurrency}
          required
          dir="ltr"
          maxLength={3}
        />
        <SelectField
          label={t('admin.common.sourceLanguage')}
          value={sourceLanguage}
          options={['ar', 'en', 'ru'].map((code) => ({
            value: code,
            label: t(`language.${code}`),
          }))}
          onChange={setSourceLanguage}
        />
        <TextField label={t('admin.common.name')} value={name} onChange={setName} required />
        <TextField
          label={t('admin.common.description')}
          value={description}
          onChange={setDescription}
        />
        <Button type="submit" disabled={action.pending || !effectiveCategory || !name.trim()}>
          {t('admin.storeDetail.createStore')}
        </Button>
      </form>
    </Card>
  );
}
