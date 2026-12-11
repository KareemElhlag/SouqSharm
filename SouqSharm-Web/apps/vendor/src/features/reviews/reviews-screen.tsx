import { Alert, Badge } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate, pageFromParams } from '../shared/vendor-api';
import { PageTitle, Pager, QueryState, VendorScreen } from '../shared/ui';
import { fetchMyReviews } from './reviews-api';

export function ReviewsScreen() {
  return (
    <VendorScreen resourceKey="vendor.reviews.resource">
      <Reviews />
    </VendorScreen>
  );
}

function Reviews() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const query = useQuery({
    queryKey: ['vendor', 'reviews', page],
    queryFn: ({ signal }) => fetchMyReviews(api, page, signal),
    placeholderData: keepPreviousData,
  });

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.reviews.title" introKey="vendor.reviews.intro" />
      <Alert tone="info" role="status">
        {t('vendor.reviews.readOnlyHint')}
      </Alert>
      <QueryState
        query={query}
        resourceKey="vendor.reviews.resource"
        isEmpty={(data) => data.items.length === 0}
      >
        {(data) => (
          <>
            <ul className="flex flex-col gap-3">
              {data.items.map((review) => (
                <li
                  key={review.id}
                  className="flex flex-col gap-1 rounded-md border border-border bg-surface p-4 text-sm"
                >
                  <div className="flex flex-wrap items-center gap-2">
                    <strong>{review.customerName}</strong>
                    <Badge tone="info">
                      {t('vendor.reviews.rating')}: {review.rating}/5
                    </Badge>
                    <span className="text-muted">
                      {t('vendor.reviews.target')}: {review.target}
                    </span>
                    <span className="text-muted">
                      {formatDate(review.createdAtUtc, i18n.language)}
                    </span>
                    {review.editedAtUtc ? (
                      <Badge tone="neutral">{t('vendor.reviews.edited')}</Badge>
                    ) : null}
                    {review.isRemoved ? (
                      <Badge tone="danger">{t('vendor.reviews.removed')}</Badge>
                    ) : null}
                  </div>
                  <p>{review.comment ?? t('vendor.reviews.noComment')}</p>
                  {review.isRemoved && review.removedReason ? (
                    <p className="text-muted">
                      {t('vendor.reviews.removedReason')}: {review.removedReason}
                    </p>
                  ) : null}
                </li>
              ))}
            </ul>
            <Pager page={data} onGo={(next) => setParams(next > 1 ? { page: String(next) } : {})} />
          </>
        )}
      </QueryState>
    </section>
  );
}
