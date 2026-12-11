import { Alert, Badge, Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate } from '../shared/vendor-api';
import { Card, DetailRow, PageTitle, QueryState, StatusBadge, VendorScreen } from '../shared/ui';
import { fetchDashboard } from './dashboard-api';

export function DashboardScreen() {
  return (
    <VendorScreen resourceKey="vendor.dashboard.resource">
      <Dashboard />
    </VendorScreen>
  );
}

function Dashboard() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const query = useQuery({
    queryKey: ['vendor', 'dashboard'],
    queryFn: ({ signal }) => fetchDashboard(api, signal),
  });

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.dashboard.title" introKey="vendor.dashboard.intro" />
      <QueryState query={query} resourceKey="vendor.dashboard.resource">
        {(data) =>
          !data.linked || !data.store ? (
            <Alert tone="warning" role="status">
              <strong>{t('vendor.dashboard.notLinkedTitle')}</strong> {t('vendor.common.notLinked')}
            </Alert>
          ) : (
            <div className="flex flex-col gap-4">
              <p className="text-sm text-muted">
                {t('vendor.dashboard.generatedAt', {
                  time: formatDate(data.generatedAtUtc, i18n.language),
                })}
              </p>
              <div className="grid gap-4 md:grid-cols-2">
                <Card title={t('vendor.dashboard.store')}>
                  <DetailRow label={t('vendor.dashboard.storeNumber')}>
                    {data.store.number}
                  </DetailRow>
                  <DetailRow label={t('vendor.common.status')}>
                    <StatusBadge status={data.store.status} />
                  </DetailRow>
                  {data.store.hasPendingProfileEdit ? (
                    <Badge tone="warning">{t('vendor.dashboard.pendingProfileEdit')}</Badge>
                  ) : null}
                  {data.store.pendingMedia > 0 ? (
                    <Badge tone="warning">
                      {t('vendor.dashboard.pendingMedia')}: {data.store.pendingMedia}
                    </Badge>
                  ) : null}
                  <div>
                    <Button asChild variant="secondary">
                      <Link to="/store">{t('vendor.dashboard.openStore')}</Link>
                    </Button>
                  </div>
                </Card>
                <Card title={t('vendor.dashboard.products')}>
                  {Object.entries(data.products?.byState ?? {}).map(([state, count]) => (
                    <DetailRow key={state} label={t(`vendor.status.${state}`, state)}>
                      {count}
                    </DetailRow>
                  ))}
                  <DetailRow label={t('vendor.dashboard.outOfStock')}>
                    {data.products?.outOfStock ?? 0}
                  </DetailRow>
                  <DetailRow label={t('vendor.dashboard.pendingOffers')}>
                    {data.products?.pendingOffers ?? 0}
                  </DetailRow>
                  <div>
                    <Button asChild variant="secondary">
                      <Link to="/products">{t('vendor.dashboard.openProducts')}</Link>
                    </Button>
                  </div>
                </Card>
                <Card title={t('vendor.orders.title')}>
                  <DetailRow label={t('vendor.dashboard.requestedOrders')}>
                    {data.requests?.requestedOrders ?? 0}
                  </DetailRow>
                  <div>
                    <Button asChild variant="secondary">
                      <Link to="/orders">{t('vendor.dashboard.openOrders')}</Link>
                    </Button>
                  </div>
                </Card>
                <Card title={t('vendor.dashboard.reviews')}>
                  <DetailRow label={t('vendor.dashboard.newReviews')}>
                    {data.reviews?.new ?? 0}
                  </DetailRow>
                  <DetailRow label={t('vendor.dashboard.totalReviews')}>
                    {data.reviews?.total ?? 0}
                  </DetailRow>
                </Card>
              </div>
              {/* Bookables/bookings are deferred by KaRim's decision: shown as deferred, no screen link. */}
              <Alert tone="info" role="status">
                <Badge tone="neutral">{t('vendor.common.deferred')}</Badge>{' '}
                {t('vendor.dashboard.deferredBookables')}
              </Alert>
            </div>
          )
        }
      </QueryState>
    </section>
  );
}
