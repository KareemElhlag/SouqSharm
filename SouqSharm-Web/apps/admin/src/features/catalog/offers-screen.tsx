import { Alert, Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate, pageFromParams } from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  ConfirmAction,
  PageTitle,
  Pager,
  QueryState,
  SelectField,
  StatusBadge,
  useAction,
} from '../shared/ui';
import { fetchOffers, fetchPendingOffers } from './catalog-api';

const STATES = ['', 'Pending', 'Approved', 'Rejected'] as const;

export function OffersScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.catalog} resourceKey="admin.offers.resource">
      <Offers />
    </AdminScreen>
  );
}

function Offers() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([
    ['admin', 'offers'],
    ['admin', 'dashboard'],
  ]);
  const [params, setParams] = useSearchParams();
  const state = params.get('state') ?? '';
  const page = pageFromParams(params);

  const query = useQuery({
    queryKey: ['admin', 'offers', { state, page }],
    queryFn: ({ signal }) =>
      state === 'Pending'
        ? fetchPendingOffers(api, page, signal)
        : fetchOffers(api, { state, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { state?: string; page?: number }) {
    const merged = { state, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.state) out.set('state', merged.state);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.offers.title" introKey="admin.offers.intro" />
      <Alert tone="info">{t('admin.offers.idsOnlyNote')}</Alert>
      <ActionFeedback action={action} />
      <div className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3">
        <SelectField
          label={t('admin.common.state')}
          value={state}
          options={STATES.map((value) => ({
            value,
            label: value === '' ? t('admin.common.all') : t(`admin.status.${value}`),
          }))}
          onChange={(value) => apply({ state: value })}
        />
      </div>
      <QueryState
        query={query}
        resourceKey="admin.offers.resource"
        permission={PERMISSIONS.catalog}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(state)}
        onClearFilters={() => setParams({})}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['product', 'discount', 'period', 'state', 'actions'] as const).map(
                      (column) => (
                        <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                          {t(`admin.offers.columns.${column}`)}
                        </th>
                      ),
                    )}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((offer) => (
                    <tr key={offer.id} className="border-t border-border">
                      <td className="px-3 py-2">
                        <Link
                          to={`/products/${offer.productId}`}
                          className="font-mono text-xs font-semibold text-primary underline"
                          dir="ltr"
                        >
                          {offer.productId}
                        </Link>
                        <div className="font-mono text-xs text-muted" dir="ltr">
                          {offer.storeId}
                        </div>
                      </td>
                      <td className="px-3 py-2">
                        {offer.kind}: {offer.value}
                        {offer.isCancelled ? (
                          <>
                            {' '}
                            <Badge tone="danger">{t('admin.status.Cancelled')}</Badge>
                          </>
                        ) : null}
                        {offer.rejectionReason ? (
                          <div className="text-muted">{offer.rejectionReason}</div>
                        ) : null}
                      </td>
                      <td className="px-3 py-2">
                        {formatDate(offer.startsAtUtc, i18n.language)} —{' '}
                        {formatDate(offer.endsAtUtc, i18n.language)}
                      </td>
                      <td className="px-3 py-2">
                        <StatusBadge status={offer.approvalState} />
                      </td>
                      <td className="px-3 py-2">
                        {offer.approvalState === 'Pending' && !offer.isCancelled ? (
                          <div className="flex flex-wrap gap-2">
                            <Button
                              variant="secondary"
                              disabled={action.pending}
                              onClick={() =>
                                void action.run(() =>
                                  api.post(`/admin/offers/${offer.id}/approve`, {
                                    body: { version: offer.version },
                                  }),
                                )
                              }
                            >
                              {t('admin.common.approve')}
                            </Button>
                            <ConfirmAction
                              label={t('admin.common.reject')}
                              title={t('admin.offers.rejectTitle')}
                              reason="required"
                              danger
                              pending={action.pending}
                              onConfirm={(reason) =>
                                action.run(() =>
                                  api.post(`/admin/offers/${offer.id}/reject`, {
                                    body: { version: offer.version, reason },
                                  }),
                                )
                              }
                            />
                          </div>
                        ) : null}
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
