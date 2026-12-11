import { Alert } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate, formatMoney, pageFromParams } from '../shared/vendor-api';
import { PageTitle, Pager, QueryState, SelectField, StatusBadge, VendorScreen } from '../shared/ui';
import { fetchMyOrders } from './orders-api';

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
    <VendorScreen resourceKey="vendor.orders.resource">
      <Orders />
    </VendorScreen>
  );
}

function Orders() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const status = params.get('status') ?? '';
  const page = pageFromParams(params);

  const query = useQuery({
    queryKey: ['vendor', 'orders', { status, page }],
    queryFn: ({ signal }) => fetchMyOrders(api, { status, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { status?: string; page?: number }) {
    const merged = { status, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.status) out.set('status', merged.status);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.orders.title" introKey="vendor.orders.intro" />
      <Alert tone="info" role="status">
        {t('vendor.orders.readOnlyHint')}
      </Alert>
      <div className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3">
        <SelectField
          label={t('vendor.common.status')}
          value={status}
          options={STATUSES.map((value) => ({
            value,
            label: value === '' ? t('vendor.common.all') : t(`vendor.status.${value}`),
          }))}
          onChange={(value) => apply({ status: value })}
        />
      </div>
      <QueryState
        query={query}
        resourceKey="vendor.orders.resource"
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(status)}
        onClearFilters={() => setParams({})}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['number', 'customer', 'status', 'total', 'created'] as const).map(
                      (column) => (
                        <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                          {t(`vendor.orders.columns.${column}`)}
                        </th>
                      ),
                    )}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((order) => (
                    <tr key={order.id} className="border-t border-border">
                      <td className="px-3 py-2">
                        <Link
                          to={`/orders/${order.id}`}
                          className="font-semibold text-primary underline"
                        >
                          {order.number}
                        </Link>
                      </td>
                      <td className="px-3 py-2">{order.customerName}</td>
                      <td className="px-3 py-2">
                        <StatusBadge status={order.status} />
                      </td>
                      <td className="px-3 py-2">
                        {formatMoney(order.total, order.currency, i18n.language)}
                      </td>
                      <td className="px-3 py-2">{formatDate(order.createdAtUtc, i18n.language)}</td>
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
