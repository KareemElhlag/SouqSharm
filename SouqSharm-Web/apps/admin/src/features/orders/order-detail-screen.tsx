import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  PERMISSIONS,
  formatDate,
  formatMoney,
  localizedName,
  nextOrderStatuses,
} from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  Card,
  ConfirmAction,
  DetailRow,
  QueryState,
  StatusBadge,
  useAction,
} from '../shared/ui';
import { fetchOrder, type OrderDetails } from './orders-api';

export function OrderDetailScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.orders} resourceKey="admin.orders.resource">
      <OrderDetail />
    </AdminScreen>
  );
}

function OrderDetail() {
  const { id = '' } = useParams();
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'orders', id],
    queryFn: ({ signal }) => fetchOrder(api, id, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <QueryState query={query} resourceKey="admin.orders.resource" permission={PERMISSIONS.orders}>
        {(order) => <OrderBody order={order} />}
      </QueryState>
    </section>
  );
}

function OrderBody({ order }: { order: OrderDetails }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([
    ['admin', 'orders'],
    ['admin', 'dashboard'],
  ]);
  const next = nextOrderStatuses(order.status);
  const money = (value: number) => formatMoney(value, order.currency, i18n.language);

  return (
    <>
      <div>
        <Link to="/orders" className="text-sm font-semibold text-primary underline">
          {t('admin.orders.backToOrders')}
        </Link>
        <h1 className="text-xl font-extrabold">
          {t('admin.orders.order')}{' '}
          <span className="font-mono" dir="ltr">
            {order.number}
          </span>
        </h1>
        <StatusBadge status={order.status} />
      </div>
      <ActionFeedback action={action} />

      <Card title={t('admin.orders.details')}>
        <DetailRow label={t('admin.orders.columns.customer')}>{order.customerName}</DetailRow>
        <DetailRow label={t('admin.orders.columns.store')}>
          <Link
            to={`/stores/${order.storeId}`}
            className="font-mono text-primary underline"
            dir="ltr"
          >
            {order.storeNumber}
          </Link>
        </DetailRow>
        <DetailRow label={t('admin.orders.columns.created')}>
          {formatDate(order.createdAtUtc, i18n.language)}
        </DetailRow>
        <DetailRow label={t('admin.orders.subtotal')}>{money(order.subtotal)}</DetailRow>
        <DetailRow label={t('admin.orders.discount')}>{money(order.discount)}</DetailRow>
        <DetailRow label={t('admin.orders.columns.total')}>
          <strong>{money(order.total)}</strong>
        </DetailRow>
      </Card>

      <Card title={t('admin.orders.lines')}>
        <div className="overflow-x-auto">
          <table className="w-full text-start text-sm">
            <thead className="bg-surface-muted">
              <tr>
                {(['product', 'quantity', 'unitPrice', 'total'] as const).map((column) => (
                  <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                    {t(`admin.orders.lineColumns.${column}`)}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {order.lines.map((line, index) => (
                <tr key={index} className="border-t border-border">
                  <td className="px-3 py-2">
                    {localizedName(line.name, i18n.language) ?? line.productId}
                    {line.variantLabel ? (
                      <span className="text-muted"> ({line.variantLabel})</span>
                    ) : null}
                    {line.extras.length > 0 ? (
                      <div className="text-muted">{line.extras.join('، ')}</div>
                    ) : null}
                  </td>
                  <td className="px-3 py-2">{line.quantity}</td>
                  <td className="px-3 py-2">{money(line.unitPrice)}</td>
                  <td className="px-3 py-2">{money(line.total)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      <Card title={t('admin.orders.changeStatus')}>
        {next.length === 0 ? (
          <p className="text-sm text-muted">
            {order.status === 'OnHold'
              ? t('admin.orders.onHoldNote')
              : t('admin.orders.closedNote')}
          </p>
        ) : (
          <div className="flex flex-wrap gap-2">
            {next.map((status) => (
              <ConfirmAction
                key={status}
                label={t(`admin.status.${status}`)}
                title={t('admin.orders.moveToTitle', { status: t(`admin.status.${status}`) })}
                {...(status === 'Cancelled' ? { description: t('admin.orders.cancelHint') } : {})}
                reason={status === 'Cancelled' ? 'required' : 'optional'}
                danger={status === 'Cancelled'}
                pending={action.pending}
                onConfirm={(note) =>
                  action.run(() =>
                    api.post(`/admin/order-requests/${order.id}/status`, {
                      body: { status, note: note || null },
                    }),
                  )
                }
              />
            ))}
          </div>
        )}
      </Card>

      <Card title={t('admin.orders.history')}>
        <ul className="flex flex-col gap-1 text-sm">
          {order.history.map((entry, index) => (
            <li key={index} className="flex flex-wrap items-center gap-2">
              {entry.from ? (
                <>
                  <StatusBadge status={entry.from} /> →
                </>
              ) : null}
              <StatusBadge status={entry.to} />
              <span className="text-muted">{formatDate(entry.atUtc, i18n.language)}</span>
              {entry.note ? <span>{entry.note}</span> : null}
            </li>
          ))}
        </ul>
      </Card>
    </>
  );
}
