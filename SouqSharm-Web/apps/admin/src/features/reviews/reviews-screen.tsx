import { Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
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
  TextField,
  useAction,
} from '../shared/ui';
import { fetchReviews } from './reviews-api';

const TARGETS = ['', 'stores', 'products', 'activities', 'courses', 'services'] as const;

export function ReviewsScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.moderation} resourceKey="admin.reviews.resource">
      <Reviews />
    </AdminScreen>
  );
}

function Reviews() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'reviews']]);
  const [params, setParams] = useSearchParams();
  const target = params.get('target') ?? '';
  const removed = params.get('removed') ?? '';
  const search = params.get('search') ?? '';
  const page = pageFromParams(params);
  const [draftSearch, setDraftSearch] = useState(search);

  const query = useQuery({
    queryKey: ['admin', 'reviews', { target, removed, search, page }],
    queryFn: ({ signal }) => fetchReviews(api, { target, removed, search, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { target?: string; removed?: string; search?: string; page?: number }) {
    const merged = { target, removed, search, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.target) out.set('target', merged.target);
    if (merged.removed) out.set('removed', merged.removed);
    if (merged.search) out.set('search', merged.search);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.reviews.title" introKey="admin.reviews.intro" />
      <ActionFeedback action={action} />
      <form
        role="search"
        className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          apply({ search: draftSearch.trim() });
        }}
      >
        <SelectField
          label={t('admin.reviews.target')}
          value={target}
          options={TARGETS.map((value) => ({
            value,
            label: value === '' ? t('admin.common.all') : t(`admin.reviews.targets.${value}`),
          }))}
          onChange={(value) => apply({ target: value })}
        />
        <SelectField
          label={t('admin.reviews.removedFilter')}
          value={removed}
          options={[
            { value: '', label: t('admin.common.all') },
            { value: 'false', label: t('admin.reviews.visible') },
            { value: 'true', label: t('admin.reviews.removed') },
          ]}
          onChange={(value) => apply({ removed: value })}
        />
        <TextField label={t('admin.common.search')} value={draftSearch} onChange={setDraftSearch} />
        <Button type="submit">{t('admin.common.apply')}</Button>
      </form>
      <QueryState
        query={query}
        resourceKey="admin.reviews.resource"
        permission={PERMISSIONS.moderation}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(target || removed || search)}
        onClearFilters={() => {
          setDraftSearch('');
          setParams({});
        }}
      >
        {(data) => (
          <>
            <ul className="flex flex-col gap-3">
              {data.items.map((review) => (
                <li
                  key={review.id}
                  className="flex flex-col gap-2 rounded-md border border-border bg-surface p-4 text-sm"
                >
                  <div className="flex flex-wrap items-center gap-2">
                    <strong>{review.customerName}</strong>
                    <Badge tone="info">
                      {t('admin.reviews.rating', { rating: review.rating })}
                    </Badge>
                    <Badge tone="neutral">
                      {t(`admin.reviews.targets.${review.target}`, {
                        defaultValue: review.target,
                      })}
                    </Badge>
                    {review.isRemoved ? (
                      <Badge tone="danger">{t('admin.reviews.removed')}</Badge>
                    ) : null}
                    <span className="text-muted">
                      {formatDate(review.createdAtUtc, i18n.language)}
                    </span>
                    {review.storeId && review.storeId !== '00000000-0000-0000-0000-000000000000' ? (
                      <Link
                        to={`/stores/${review.storeId}`}
                        className="font-semibold text-primary underline"
                      >
                        {t('admin.reviews.openStore')}
                      </Link>
                    ) : null}
                  </div>
                  {review.comment ? <p>{review.comment}</p> : null}
                  {review.removedReason ? (
                    <p className="text-muted">
                      {t('admin.common.rejectionReason')}: {review.removedReason}
                    </p>
                  ) : null}
                  {!review.isRemoved ? (
                    <div>
                      <ConfirmAction
                        label={t('admin.reviews.remove')}
                        title={t('admin.reviews.removeTitle')}
                        description={t('admin.reviews.removeHint')}
                        reason="required"
                        danger
                        pending={action.pending}
                        onConfirm={(reason) =>
                          action.run(() =>
                            api.delete(`/admin/reviews/${review.id}`, { body: { reason } }),
                          )
                        }
                      />
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
            <Pager page={data} onGo={(next) => apply({ page: next })} />
          </>
        )}
      </QueryState>
    </section>
  );
}
