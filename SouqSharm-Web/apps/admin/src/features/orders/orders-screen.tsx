import { Button } from '@souqsharm/ui';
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
import { fetchOrders } from './orders-api';

const STATUSES = [
  '',
  'Requested',
  'Contacted',
  'Paid',
  'Shipped',
  'Delivered',
  'Cancelled',
  'OnHold',
] as const;

export function OrdersScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.orders} resourceKey="admin.orders.resource">
      <Orders />
    </AdminScreen>
  );
}

function Orders() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const number = params.get('number') ?? '';
  const page = pageFromParams(params);
  const [draftNumber, setDraftNumber] = useState(number);

  const query = useQuery({
    queryKey: ['admin', 'orders', { status, number, page }],
    queryFn: ({ signal }) => fetchOrders(api, { status, number, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { status?: string; number?: string; page?: number }) {
    const merged = { status, number, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.status) out.set('status', merged.status);
    if (merged.number) out.set('number', merged.number);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.orders.title" introKey="admin.orders.intro" />
      <form
        role="search"
        className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          apply({ number: draftNumber.trim() });
        }}
      >
        <SelectField
          label={t('admin.common.status')}
          value={status}
          options={STATUSES.map((value) => ({
            value,
            label: value === '' ? t('admin.common.all') : t(`admin.status.${value}`),
          }))}
          onChange={(value) => apply({ status: value })}
        />
        <TextField
          label={t('admin.orders.number')}
          value={draftNumber}
          onChange={setDraftNumber}
          dir="ltr"
        />
        <Button type="submit">{t('admin.common.apply')}</Button>
      </form>
      <QueryState
        query={query}
        resourceKey="admin.orders.resource"
        permission={PERMISSIONS.orders}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(status || number)}
        onClearFilters={() => {
          setDraftNumber('');
          setParams({});
        }}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['number', 'store', 'customer', 'total', 'status', 'created'] as const).map(
                      (column) => (
                        <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                          {t(`admin.orders.columns.${column}`)}
                        </th>
                      ),
                    )}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((item) => (
                    <tr key={item.id} className="border-t border-border">
                      <td className="px-3 py-2" dir="ltr">
                        <Link
                          to={`/orders/${item.id}`}
                          className="font-mono font-semibold text-primary underline"
                        >
                          {item.number}
                        </Link>
                      </td>
                      <td className="px-3 py-2" dir="ltr">
                        <Link
                          to={`/stores/${item.storeId}`}
                          className="font-mono text-primary underline"
                        >
                          {item.storeNumber}
                        </Link>
                      </td>
                      <td className="px-3 py-2">{item.customerName}</td>
                      <td className="px-3 py-2">
                        {formatMoney(item.total, item.currency, i18n.language)}
                      </td>
                      <td className="px-3 py-2">
                        <StatusBadge status={item.status} />
                      </td>
                      <td className="px-3 py-2">{formatDate(item.createdAtUtc, i18n.language)}</td>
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
