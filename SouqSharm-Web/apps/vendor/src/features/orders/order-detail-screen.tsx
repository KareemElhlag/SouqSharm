import { Alert } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate, formatMoney, localizedName } from '../shared/vendor-api';
import { Card, DetailRow, PageTitle, QueryState, StatusBadge, VendorScreen } from '../shared/ui';
import { fetchMyOrder } from './orders-api';

export function OrderDetailScreen() {
  return (
    <VendorScreen resourceKey="vendor.orders.detailResource">
      <OrderDetail />
    </VendorScreen>
  );
}

function OrderDetail() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const { id = '' } = useParams();
  const query = useQuery({
    queryKey: ['vendor', 'order', id],
    queryFn: ({ signal }) => fetchMyOrder(api, id, signal),
  });

  return (
    <section className="flex flex-col gap-4">
      <Link to="/orders" className="text-sm font-semibold text-primary underline">
        {t('vendor.orders.backToOrders')}
      </Link>
      <PageTitle titleKey="vendor.orders.title" />
      <Alert tone="info" role="status">
        {t('vendor.orders.readOnlyHint')}
      </Alert>
      <QueryState query={query} resourceKey="vendor.orders.detailResource">
        {(order) => (
          <div className="flex flex-col gap-4">
            <Card title={order.number}>
              <DetailRow label={t('vendor.common.customer')}>{order.customerName}</DetailRow>
              <DetailRow label={t('vendor.common.status')}>
                <StatusBadge status={order.status} />
              </DetailRow>
              <DetailRow label={t('vendor.common.created')}>
                {formatDate(order.createdAtUtc, i18n.language)}
              </DetailRow>
              <DetailRow label={t('vendor.orders.subtotal')}>
                {formatMoney(order.subtotal, order.currency, i18n.language)}
              </DetailRow>
              <DetailRow label={t('vendor.orders.discount')}>
                {formatMoney(order.discount, order.currency, i18n.language)}
              </DetailRow>
              <DetailRow label={t('vendor.common.total')}>
                {formatMoney(order.total, order.currency, i18n.language)}
              </DetailRow>
            </Card>
            <Card title={t('vendor.orders.lines')}>
              <div className="overflow-x-auto rounded-md border border-border">
                <table className="w-full text-start text-sm">
                  <thead className="bg-surface-muted">
                    <tr>
                      <th scope="col" className="px-3 py-2 text-start font-semibold">
                        {t('vendor.orders.lineName')}
                      </th>
                      <th scope="col" className="px-3 py-2 text-start font-semibold">
                        {t('vendor.orders.unitPrice')}
                      </th>
                      <th scope="col" className="px-3 py-2 text-start font-semibold">
                        {t('vendor.common.quantity')}
                      </th>
                      <th scope="col" className="px-3 py-2 text-start font-semibold">
                        {t('vendor.common.total')}
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {order.lines.map((line, index) => (
                      <tr key={`${line.productId}-${index}`} className="border-t border-border">
                        <td className="px-3 py-2">
                          {localizedName(line.name, i18n.language) ?? line.productId}
                          {line.variantLabel ? ` — ${line.variantLabel}` : ''}
                          {line.extras.length > 0 ? ` (${line.extras.join(', ')})` : ''}
                        </td>
                        <td className="px-3 py-2">
                          {formatMoney(line.unitPrice, order.currency, i18n.language)}
                        </td>
                        <td className="px-3 py-2">{line.quantity}</td>
                        <td className="px-3 py-2">
                          {formatMoney(line.total, order.currency, i18n.language)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </Card>
            <Card title={t('vendor.orders.history')}>
              <ul className="flex flex-col gap-2 text-sm">
                {order.history.map((entry, index) => (
                  <li key={`${entry.atUtc}-${index}`} className="flex flex-wrap items-center gap-2">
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
          </div>
        )}
      </QueryState>
    </section>
  );
}
