import { Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate, formatMoney, pageFromParams } from '../shared/admin-api';
import {
  AdminScreen,
  PageTitle,
  Pager,
  QueryState,
  SelectField,
  StatusBadge,
  TextField,
} from '../shared/ui';
import { fetchPendingProducts, fetchProducts } from './catalog-api';

const STATES = ['', 'Pending', 'Approved', 'Rejected', 'Archived'] as const;

export function ProductsScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.catalog} resourceKey="admin.products.resource">
      <Products />
    </AdminScreen>
  );
}

function Products() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const state = params.get('state') ?? '';
  const search = params.get('search') ?? '';
  const page = pageFromParams(params);
  const [draftSearch, setDraftSearch] = useState(search);
  const pendingOnly = state === 'Pending';

  const query = useQuery({
    queryKey: ['admin', 'products', { state, search, page }],
    queryFn: ({ signal }) =>
      pendingOnly && !search
        ? fetchPendingProducts(api, page, signal)
        : fetchProducts(api, { state, search, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { state?: string; search?: string; page?: number }) {
    const merged = { state, search, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.state) out.set('state', merged.state);
    if (merged.search) out.set('search', merged.search);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.products.title" introKey="admin.products.intro" />
      <form
        role="search"
        className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          apply({ search: draftSearch.trim() });
        }}
      >
        <SelectField
          label={t('admin.common.state')}
          value={state}
          options={STATES.map((value) => ({
            value,
            label: value === '' ? t('admin.common.all') : t(`admin.status.${value}`),
          }))}
          onChange={(value) => apply({ state: value })}
        />
        <TextField label={t('admin.common.search')} value={draftSearch} onChange={setDraftSearch} />
        <Button type="submit">{t('admin.common.apply')}</Button>
      </form>
      <QueryState
        query={query}
        resourceKey="admin.products.resource"
        permission={PERMISSIONS.catalog}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(state || search)}
        onClearFilters={() => {
          setDraftSearch('');
          setParams({});
        }}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['name', 'price', 'stock', 'state', 'submitted'] as const).map((column) => (
                      <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                        {t(`admin.products.columns.${column}`)}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((item) => (
                    <tr key={item.id} className="border-t border-border">
                      <td className="px-3 py-2">
                        <Link
                          to={`/products/${item.id}`}
                          className="font-semibold text-primary underline"
                        >
                          {item.name}
                        </Link>{' '}
                        {item.isArchived ? (
                          <Badge tone="neutral">{t('admin.status.Archived')}</Badge>
                        ) : null}
                      </td>
                      <td className="px-3 py-2">
                        {formatMoney(item.price, item.currency, i18n.language)}
                      </td>
                      <td className="px-3 py-2">{item.totalStock}</td>
                      <td className="px-3 py-2">
                        <StatusBadge status={item.approvalState} />
                      </td>
                      <td className="px-3 py-2">
                        {formatDate(item.submittedAtUtc, i18n.language)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={data} onGo={(next) => apply({ page: next })} />
          </>
        )}
      </QueryState>
    </section>
  );
}
