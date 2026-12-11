import { hasPermission, useSession } from '@souqsharm/auth';
import { Alert, Badge, Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  PERMISSIONS,
  formatDate,
  hasAnyTranslation,
  localizedName,
  translationsFrom,
  translationsPayload,
  type Translations,
} from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  Card,
  ConfirmAction,
  DetailRow,
  QueryState,
  StatusBadge,
  TextField,
  TranslationsFields,
  useAction,
  type ActionState,
} from '../shared/ui';
import {
  fetchMerchants,
  fetchStore,
  storeName,
  type MerchantItem,
  type StoreDetails,
} from './stores-api';
import { InventorySyncCard, SettingsCard } from './store-settings';

export function StoreDetailScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.stores} resourceKey="admin.storeDetail.resource">
      <StoreDetail />
    </AdminScreen>
  );
}

function StoreDetail() {
  const { id = '' } = useParams();
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'stores', id],
    queryFn: ({ signal }) => fetchStore(api, id, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <QueryState
        query={query}
        resourceKey="admin.storeDetail.resource"
        permission={PERMISSIONS.stores}
      >
        {(store) => <StoreBody key={store.id} store={store} />}
      </QueryState>
    </section>
  );
}

function StoreBody({ store }: { store: StoreDetails }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const session = useSession();
  const action = useAction([
    ['admin', 'stores'],
    ['admin', 'dashboard'],
  ]);
  const name = storeName(store.name, i18n.language);
  const base = `/admin/stores/${store.id}`;
  const post = (path: string, body?: unknown) => () =>
    api.post(path, body === undefined ? undefined : { body });
  const put = (path: string, body: unknown) => () => api.put(path, { body });

  return (
    <>
      <div>
        <Link to="/stores" className="text-sm font-semibold text-primary underline">
          {t('admin.storeDetail.backToStores')}
        </Link>
        <h1 className="text-xl font-extrabold">
          {name ?? t('stores.noName')}{' '}
          <span className="font-mono text-base text-muted" dir="ltr">
            {store.storeNumber}
          </span>
        </h1>
        <StatusBadge status={store.status} />
      </div>
      <ActionFeedback action={action} />

      <Card title={t('admin.storeDetail.statusActions')}>
        <div className="flex flex-wrap gap-2">
          {store.status === 'Draft' ? (
            <ConfirmAction
              label={t('admin.storeDetail.activate')}
              title={t('admin.storeDetail.activateTitle')}
              description={t('admin.storeDetail.activateHint')}
              pending={action.pending}
              onConfirm={() => action.run(post(`${base}/activate`))}
            />
          ) : null}
          {store.status === 'Active' ? (
            <>
              <ConfirmAction
                label={t('admin.storeDetail.suspend')}
                title={t('admin.storeDetail.suspendTitle')}
                reason="required"
                danger
                pending={action.pending}
                onConfirm={(reason) => action.run(post(`${base}/suspend`, { reason }))}
              />
              <ConfirmAction
                label={t('admin.storeDetail.suspendWithOwner')}
                title={t('admin.storeDetail.suspendWithOwnerTitle')}
                description={t('admin.storeDetail.suspendWithOwnerHint')}
                reason="required"
                danger
                pending={action.pending}
                onConfirm={(reason) => action.run(post(`${base}/suspend-with-owner`, { reason }))}
              />
            </>
          ) : null}
          {store.status === 'Suspended' ? (
            <>
              <ConfirmAction
                label={t('admin.storeDetail.restore')}
                title={t('admin.storeDetail.restoreTitle')}
                reason="optional"
                pending={action.pending}
                onConfirm={(note) => action.run(post(`${base}/restore`, note ? { note } : {}))}
              />
              <ConfirmAction
                label={t('admin.storeDetail.restoreWithOwner')}
                title={t('admin.storeDetail.restoreWithOwnerTitle')}
                reason="optional"
                pending={action.pending}
                onConfirm={(note) =>
                  action.run(post(`${base}/restore-with-owner`, note ? { note } : {}))
                }
              />
            </>
          ) : null}
          {store.status !== 'Closed' ? (
            <ConfirmAction
              label={t('admin.storeDetail.close')}
              title={t('admin.storeDetail.closeTitle')}
              description={t('admin.storeDetail.closeHint')}
              reason="required"
              danger
              pending={action.pending}
              onConfirm={(reason) => action.run(post(`${base}/close`, { reason }))}
            />
          ) : (
            <p className="text-sm text-muted">{t('admin.storeDetail.closedNote')}</p>
          )}
        </div>
        {store.statusHistory.length > 0 ? (
          <ul className="flex flex-col gap-1 text-sm">
            {store.statusHistory.map((entry, index) => (
              <li key={index} className="flex flex-wrap items-center gap-2">
                <StatusBadge status={entry.from} /> → <StatusBadge status={entry.to} />
                <span className="text-muted">{formatDate(entry.atUtc, i18n.language)}</span>
                {entry.reason ? <span>{entry.reason}</span> : null}
              </li>
            ))}
          </ul>
        ) : null}
      </Card>

      <OwnerCard store={store} action={action} />
      <ProfileReviewCard store={store} action={action} />
      <MediaCard store={store} action={action} />
      <SettingsCard store={store} action={action} put={put} />

      {hasPermission(session, PERMISSIONS.stock) ? (
        <InventorySyncCard storeId={store.id} action={action} />
      ) : null}
    </>
  );
}

function OwnerCard({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [search, setSearch] = useState('');
  const [submitted, setSubmitted] = useState('');
  const merchants = useQuery({
    queryKey: ['admin', 'merchants', submitted],
    queryFn: ({ signal }) => fetchMerchants(api, submitted, true, signal),
    enabled: submitted.length > 0,
  });
  const base = `/admin/stores/${store.id}`;

  function pick(merchant: MerchantItem) {
    const run = store.ownerUserId
      ? () => api.put(`${base}/owner`, { body: { userId: merchant.userId } })
      : () => api.post(`${base}/owner`, { body: { userId: merchant.userId } });
    void action.run(run);
  }

  return (
    <Card title={t('admin.storeDetail.owner')}>
      {store.ownerUserId ? (
        <DetailRow label={t('admin.storeDetail.currentOwner')}>
          <span className="font-mono" dir="ltr">
            {store.ownerUserId}
          </span>
        </DetailRow>
      ) : (
        <p className="text-sm text-muted">{t('admin.storeDetail.noOwner')}</p>
      )}
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          setSubmitted(search.trim());
        }}
      >
        <TextField
          label={
            store.ownerUserId ? t('admin.storeDetail.transferTo') : t('admin.storeDetail.linkOwner')
          }
          value={search}
          onChange={setSearch}
          hint={t('admin.storeDetail.merchantSearchHint')}
        />
        <Button type="submit" variant="secondary">
          {t('admin.common.search')}
        </Button>
      </form>
      {submitted ? (
        <QueryState query={merchants} resourceKey="admin.storeDetail.merchants">
          {(page) =>
            page.items.length === 0 ? (
              <p className="text-sm text-muted">{t('admin.storeDetail.noMerchants')}</p>
            ) : (
              <ul className="flex flex-col gap-2">
                {page.items.map((merchant) => (
                  <li
                    key={merchant.userId}
                    className="flex flex-wrap items-center gap-3 rounded-md border border-border px-3 py-2 text-sm"
                  >
                    <span className="font-semibold">{merchant.displayName}</span>
                    <span className="text-muted" dir="ltr">
                      {merchant.email ?? merchant.phone ?? ''}
                    </span>
                    <StatusBadge status={merchant.accountStatus} />
                    <span className="ms-auto">
                      <Button
                        variant="secondary"
                        disabled={!merchant.canBeLinked || action.pending}
                        onClick={() => pick(merchant)}
                      >
                        {store.ownerUserId
                          ? t('admin.storeDetail.transfer')
                          : t('admin.storeDetail.link')}
                      </Button>
                    </span>
                  </li>
                ))}
              </ul>
            )
          }
        </QueryState>
      ) : null}
      {store.ownerUserId ? (
        <div>
          <ConfirmAction
            label={t('admin.storeDetail.unlinkOwner')}
            title={t('admin.storeDetail.unlinkTitle')}
            description={t('admin.storeDetail.unlinkHint')}
            danger
            pending={action.pending}
            onConfirm={() => action.run(() => api.delete(`${base}/owner`))}
          />
        </div>
      ) : null}
    </Card>
  );
}

function ProfileReviewCard({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [names, setNames] = useState<Translations>(() => translationsFrom(store.name));
  const [descriptions, setDescriptions] = useState<Translations>(() =>
    translationsFrom(store.description),
  );
  useEffect(() => {
    setNames(translationsFrom(store.name));
    setDescriptions(translationsFrom(store.description));
  }, [store.name, store.description]);

  if (!store.pendingRevisionId && store.ownerUserId) {
    return (
      <Card title={t('admin.storeDetail.profile')}>
        <p className="text-sm text-muted">{t('admin.storeDetail.noPendingEdit')}</p>
        <ProfileTexts store={store} />
      </Card>
    );
  }

  const revisionId = store.pendingRevisionId;
  return (
    <Card title={t('admin.storeDetail.profile')}>
      {revisionId ? (
        <>
          <Alert tone="warning">{t('admin.storeDetail.pendingEditGap')}</Alert>
          <TranslationsFields
            legend={t('admin.storeDetail.approveWithTranslations')}
            names={names}
            onNames={setNames}
            descriptions={descriptions}
            onDescriptions={setDescriptions}
          />
          <div className="flex flex-wrap gap-2">
            <Button
              disabled={!hasAnyTranslation(names) || action.pending}
              pending={action.pending}
              onClick={() =>
                void action.run(() =>
                  api.post(
                    `${`/admin/stores/${store.id}`}/profile-revisions/${revisionId}/approve`,
                    {
                      body: {
                        names: translationsPayload(names),
                        descriptions: translationsPayload(descriptions),
                      },
                    },
                  ),
                )
              }
            >
              {t('admin.common.approve')}
            </Button>
            <ConfirmAction
              label={t('admin.common.reject')}
              title={t('admin.storeDetail.rejectEditTitle')}
              reason="required"
              danger
              pending={action.pending}
              onConfirm={(reason) =>
                action.run(() =>
                  api.post(`/admin/stores/${store.id}/profile-revisions/${revisionId}/reject`, {
                    body: { reason },
                  }),
                )
              }
            />
          </div>
        </>
      ) : (
        <>
          <p className="text-sm text-muted">{t('admin.storeDetail.staffProfileHint')}</p>
          <TranslationsFields
            legend={t('admin.storeDetail.setProfile')}
            names={names}
            onNames={setNames}
            descriptions={descriptions}
            onDescriptions={setDescriptions}
          />
          <div>
            <Button
              disabled={!hasAnyTranslation(names) || action.pending}
              pending={action.pending}
              onClick={() =>
                void action.run(() =>
                  api.put(`/admin/stores/${store.id}/profile`, {
                    body: {
                      sourceLanguage: 'ar',
                      names: translationsPayload(names),
                      descriptions: translationsPayload(descriptions),
                    },
                  }),
                )
              }
            >
              {t('admin.common.save')}
            </Button>
          </div>
        </>
      )}
    </Card>
  );
}

function ProfileTexts({ store }: { store: StoreDetails }) {
  const { t, i18n } = useTranslation();
  const name = storeName(store.name, i18n.language);
  const description = localizedName(store.description, i18n.language);
  return (
    <div className="flex flex-col gap-1">
      <DetailRow label={t('admin.common.name')}>{name ?? t('stores.noName')}</DetailRow>
      {description ? (
        <DetailRow label={t('admin.common.description')}>{description}</DetailRow>
      ) : null}
    </div>
  );
}

function MediaCard({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  return (
    <Card title={t('admin.storeDetail.media')}>
      {store.media.length === 0 ? (
        <p className="text-sm text-muted">{t('admin.storeDetail.noMedia')}</p>
      ) : (
        <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {store.media.map((media) => (
            <li key={media.id} className="flex flex-col gap-2 rounded-md border border-border p-3">
              {media.url ? (
                <img
                  src={media.url}
                  alt={t('admin.storeDetail.mediaAlt', { role: media.role })}
                  className="h-36 w-full rounded-md object-cover"
                />
              ) : (
                <div className="flex h-36 items-center justify-center rounded-md bg-surface-muted text-sm text-muted">
                  {media.kind}
                </div>
              )}
              <div className="flex flex-wrap items-center gap-2 text-sm">
                <Badge tone="neutral">{media.role}</Badge>
                <Badge tone="neutral">{media.kind}</Badge>
                <StatusBadge status={media.state} />
              </div>
              {media.rejectionReason ? (
                <p className="text-sm text-muted">{media.rejectionReason}</p>
              ) : null}
              {media.state === 'Pending' ? (
                <div className="flex flex-wrap gap-2">
                  <Button
                    variant="secondary"
                    disabled={action.pending}
                    onClick={() =>
                      void action.run(() =>
                        api.post(`/admin/stores/${store.id}/media/${media.id}/approve`),
                      )
                    }
                  >
                    {t('admin.common.approve')}
                  </Button>
                  <ConfirmAction
                    label={t('admin.common.reject')}
                    title={t('admin.storeDetail.rejectMediaTitle')}
                    reason="required"
                    danger
                    pending={action.pending}
                    onConfirm={(reason) =>
                      action.run(() =>
                        api.post(`/admin/stores/${store.id}/media/${media.id}/reject`, {
                          body: { reason },
                        }),
                      )
                    }
                  />
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
