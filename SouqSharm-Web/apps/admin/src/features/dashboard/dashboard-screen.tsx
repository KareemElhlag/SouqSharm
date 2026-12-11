import { hasPermission, useSession } from '@souqsharm/auth';
import { Badge } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate, pageFromParams } from '../shared/admin-api';
import { AdminScreen, Card, PageTitle, Pager, QueryState, StatusBadge } from '../shared/ui';
import { fetchProductsByStore, fetchSummary } from './dashboard-api';

function Stat({ label, value, to }: { label: string; value: number; to?: string }) {
  const body = (
    <>
      <span className="text-2xl font-extrabold">{value}</span>
      <span className="text-sm text-muted">{label}</span>
    </>
  );
  const className = 'flex flex-col gap-1 rounded-md border border-border bg-surface p-4';
  return to ? (
    <Link to={to} className={`${className} hover:bg-surface-muted`}>
      {body}
    </Link>
  ) : (
    <div className={className}>{body}</div>
  );
}

export function DashboardScreen() {
  return (
    <AdminScreen resourceKey="admin.dashboard.resource">
      <Dashboard />
    </AdminScreen>
  );
}

function Dashboard() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const session = useSession();
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const canCatalog = hasPermission(session, PERMISSIONS.catalog);

  const summary = useQuery({
    queryKey: ['admin', 'dashboard', 'summary'],
    queryFn: ({ signal }) => fetchSummary(api, signal),
  });
  const byStore = useQuery({
    queryKey: ['admin', 'dashboard', 'products-by-store', page],
    queryFn: ({ signal }) => fetchProductsByStore(api, page, signal),
    placeholderData: keepPreviousData,
    enabled: canCatalog,
  });

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.dashboard.title" introKey="admin.dashboard.intro" />
      <QueryState query={summary} resourceKey="admin.dashboard.resource">
        {(data) => (
          <>
            <p className="text-xs text-muted">
              {t('admin.dashboard.generatedAt', {
                time: formatDate(data.generatedAtUtc, i18n.language),
              })}
            </p>
            {data.stores ? (
              <Card title={t('admin.dashboard.stores')}>
                <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
                  <Stat
                    label={t('admin.dashboard.pendingProfileEdits')}
                    value={data.stores.pendingProfileEdits}
                    to="/stores/review"
                  />
                  <Stat
                    label={t('admin.dashboard.pendingMedia')}
                    value={data.stores.pendingMedia}
                    to="/stores/review"
                  />
                  {Object.entries(data.stores.byStatus).map(([status, count]) => (
                    <div
                      key={status}
                      className="flex flex-col gap-1 rounded-md border border-border bg-surface p-4"
                    >
                      <span className="text-2xl font-extrabold">{count}</span>
                      <StatusBadge status={status} />
                    </div>
                  ))}
                </div>
              </Card>
            ) : null}
            {data.catalog ? (
              <Card title={t('admin.dashboard.catalog')}>
                <div className="grid grid-cols-2 gap-3 md:grid-cols-3">
                  <Stat
                    label={t('admin.dashboard.pendingProducts')}
                    value={data.catalog.pendingProducts}
                    to="/products?state=Pending"
                  />
                  <Stat
                    label={t('admin.dashboard.pendingOffers')}
                    value={data.catalog.pendingOffers}
                    to="/offers?state=Pending"
                  />
                  <div className="flex flex-col gap-1 rounded-md border border-border bg-surface p-4">
                    <span className="text-2xl font-extrabold">{data.catalog.pendingBookables}</span>
                    <span className="text-sm text-muted">
                      {t('admin.dashboard.pendingBookables')}{' '}
                      <Badge tone="neutral">{t('admin.common.deferred')}</Badge>
                    </span>
                  </div>
                </div>
              </Card>
            ) : null}
            {data.requests ? (
              <Card title={t('admin.dashboard.requests')}>
                <div className="grid grid-cols-2 gap-3 md:grid-cols-3">
                  <Stat
                    label={t('admin.dashboard.requestedOrders')}
                    value={data.requests.requestedOrders}
                    to="/orders?status=Requested"
                  />
                  <div className="flex flex-col gap-1 rounded-md border border-border bg-surface p-4">
                    <span className="text-2xl font-extrabold">
                      {data.requests.requestedBookings}
                    </span>
                    <span className="text-sm text-muted">
                      {t('admin.dashboard.requestedBookings')}{' '}
                      <Badge tone="neutral">{t('admin.common.deferred')}</Badge>
                    </span>
                  </div>
                </div>
              </Card>
            ) : null}
            {data.registrations ? (
              <Card title={t('admin.dashboard.registrations')}>
                <div className="grid grid-cols-2 gap-3">
                  <Stat
                    label={t('admin.dashboard.newIndividuals')}
                    value={data.registrations.individuals}
                    to="/users?type=individual"
                  />
                  <Stat
                    label={t('admin.dashboard.newMerchants')}
                    value={data.registrations.merchants}
                    to="/users?type=merchant"
                  />
                </div>
              </Card>
            ) : null}
          </>
        )}
      </QueryState>

      {canCatalog ? (
        <Card title={t('admin.dashboard.productsByStore')}>
          <QueryState
            query={byStore}
            resourceKey="admin.dashboard.productsByStore"
            permission={PERMISSIONS.catalog}
            isEmpty={(data) => data.items.length === 0}
          >
            {(data) => (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full text-start text-sm">
                    <thead className="bg-surface-muted">
                      <tr>
                        {(
                          ['store', 'pending', 'approved', 'rejected', 'archived', 'total'] as const
                        ).map((column) => (
                          <th
                            key={column}
                            scope="col"
                            className="px-3 py-2 text-start font-semibold"
                          >
                            {t(`admin.dashboard.columns.${column}`)}
                          </th>
                        ))}
                      </tr>
                    </thead>
                    <tbody>
                      {data.items.map((item) => (
                        <tr key={item.storeId} className="border-t border-border">
                          <td className="px-3 py-2" dir="ltr">
                            <Link
                              className="font-mono font-semibold text-primary underline"
                              to={`/stores/${item.storeId}`}
                            >
                              {item.storeNumber ?? item.storeId}
                            </Link>
                          </td>
                          <td className="px-3 py-2">{item.pending}</td>
                          <td className="px-3 py-2">{item.approved}</td>
                          <td className="px-3 py-2">{item.rejected}</td>
                          <td className="px-3 py-2">{item.archived}</td>
                          <td className="px-3 py-2 font-semibold">{item.total}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                <Pager
                  page={data}
                  onGo={(next) => setParams(next > 1 ? { page: String(next) } : {})}
                />
              </>
            )}
          </QueryState>
        </Card>
      ) : null}
    </section>
  );
}
