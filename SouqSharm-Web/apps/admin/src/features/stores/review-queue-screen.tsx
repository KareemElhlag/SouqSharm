import { Badge } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate } from '../shared/admin-api';
import { AdminScreen, PageTitle, QueryState } from '../shared/ui';
import { fetchReviewQueue } from './stores-api';

export function ReviewQueueScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.stores} resourceKey="admin.reviewQueue.resource">
      <ReviewQueue />
    </AdminScreen>
  );
}

function ReviewQueue() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'stores', 'review-queue'],
    queryFn: ({ signal }) => fetchReviewQueue(api, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.reviewQueue.title" introKey="admin.reviewQueue.intro" />
      <QueryState
        query={query}
        resourceKey="admin.reviewQueue.resource"
        permission={PERMISSIONS.stores}
        isEmpty={(items) => items.length === 0}
      >
        {(items) => (
          <ul className="flex flex-col gap-2">
            {items.map((item) => (
              <li
                key={`${item.storeId}-${item.itemId}`}
                className="flex flex-wrap items-center gap-3 rounded-md border border-border bg-surface px-3 py-2 text-sm"
              >
                <Link
                  to={`/stores/${item.storeId}`}
                  className="font-mono font-semibold text-primary underline"
                  dir="ltr"
                >
                  {item.storeNumber}
                </Link>
                <Badge tone="warning">
                  {item.kind === 'profile'
                    ? t('admin.reviewQueue.profileEdit')
                    : item.kind === 'media'
                      ? t('admin.reviewQueue.media')
                      : item.kind}
                </Badge>
                <span className="text-muted">{formatDate(item.submittedAtUtc, i18n.language)}</span>
                <Link
                  to={`/stores/${item.storeId}`}
                  className="ms-auto font-semibold text-primary underline"
                >
                  {t('admin.common.review')}
                </Link>
              </li>
            ))}
          </ul>
        )}
      </QueryState>
    </section>
  );
}
