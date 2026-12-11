import { Badge, Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  PERMISSIONS,
  formatMoney,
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
  TranslationsFields,
  useAction,
} from '../shared/ui';
import { fetchProduct, type ProductDetails } from './catalog-api';

export function ProductDetailScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.catalog} resourceKey="admin.products.resource">
      <ProductDetail />
    </AdminScreen>
  );
}

function ProductDetail() {
  const { id = '' } = useParams();
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'products', id],
    queryFn: ({ signal }) => fetchProduct(api, id, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <QueryState
        query={query}
        resourceKey="admin.products.resource"
        permission={PERMISSIONS.catalog}
      >
        {(product) => <ProductBody key={product.id} product={product} />}
      </QueryState>
    </section>
  );
}

function ProductBody({ product }: { product: ProductDetails }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([
    ['admin', 'products'],
    ['admin', 'dashboard'],
  ]);
  const [names, setNames] = useState<Translations>(() => translationsFrom(product.name));
  const [descriptions, setDescriptions] = useState<Translations>(() =>
    translationsFrom(product.description),
  );
  useEffect(() => {
    setNames(translationsFrom(product.name));
    setDescriptions(translationsFrom(product.description));
  }, [product.name, product.description]);

  const name = localizedName(product.name, i18n.language);
  const description = localizedName(product.description, i18n.language);

  return (
    <>
      <div>
        <Link to="/products" className="text-sm font-semibold text-primary underline">
          {t('admin.products.backToProducts')}
        </Link>
        <h1 className="text-xl font-extrabold">{name ?? product.id}</h1>
        <div className="flex flex-wrap gap-2">
          <StatusBadge status={product.approvalState} />
          {product.isArchived ? <Badge tone="neutral">{t('admin.status.Archived')}</Badge> : null}
        </div>
      </div>
      <ActionFeedback action={action} />
      {product.rejectionReason ? (
        <p className="text-sm text-muted">
          {t('admin.common.rejectionReason')}: {product.rejectionReason}
        </p>
      ) : null}

      <Card title={t('admin.products.details')}>
        <DetailRow label={t('admin.common.description')}>
          {description ?? t('admin.common.none')}
        </DetailRow>
        <DetailRow label={t('admin.products.columns.price')}>
          {formatMoney(product.price, product.currency, i18n.language)}
        </DetailRow>
        <DetailRow label={t('admin.products.columns.stock')}>{product.totalStock}</DetailRow>
        <DetailRow label={t('admin.products.store')}>
          <Link
            to={`/stores/${product.storeId}`}
            className="font-mono text-primary underline"
            dir="ltr"
          >
            {product.storeId}
          </Link>
        </DetailRow>
        {product.sku ? (
          <DetailRow label="SKU">
            <span dir="ltr">{product.sku}</span>
          </DetailRow>
        ) : null}
        {product.barcode ? (
          <DetailRow label={t('admin.products.barcode')}>
            <span dir="ltr">{product.barcode}</span>
          </DetailRow>
        ) : null}
        <DetailRow label={t('admin.common.sourceLanguage')}>
          {t(`language.${product.sourceLanguage}`, { defaultValue: product.sourceLanguage })}
        </DetailRow>
        {product.features.length > 0 ? (
          <DetailRow label={t('admin.products.features')}>
            <ul className="list-inside list-disc">
              {product.features.map((feature, index) => (
                <li key={index}>{localizedName(feature, i18n.language) ?? ''}</li>
              ))}
            </ul>
          </DetailRow>
        ) : null}
      </Card>

      {product.media.length > 0 ? (
        <Card title={t('admin.storeDetail.media')}>
          <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {product.media.map((media) => (
              <li key={media.fileKey} className="flex flex-col gap-2">
                {media.url ? (
                  <img
                    src={media.url}
                    alt={name ?? media.kind}
                    className="h-36 w-full rounded-md object-cover"
                  />
                ) : (
                  <div className="flex h-36 items-center justify-center rounded-md bg-surface-muted text-sm text-muted">
                    {media.kind}
                  </div>
                )}
                <Badge tone="neutral">{media.kind}</Badge>
              </li>
            ))}
          </ul>
        </Card>
      ) : null}

      {product.variants.length > 0 ? (
        <Card title={t('admin.products.variants')}>
          <ul className="flex flex-col gap-1 text-sm">
            {product.variants.map((variant) => (
              <li key={variant.id} className="flex flex-wrap gap-3">
                <span>{[variant.color, variant.size].filter(Boolean).join(' / ') || '—'}</span>
                {variant.sku ? <span dir="ltr">{variant.sku}</span> : null}
                <span className="text-muted">
                  {t('admin.products.columns.stock')}: {variant.stock}
                </span>
              </li>
            ))}
          </ul>
        </Card>
      ) : null}

      {product.extras.length > 0 ? (
        <Card title={t('admin.products.extras')}>
          <ul className="flex flex-col gap-1 text-sm">
            {product.extras.map((extra) => (
              <li key={extra.id} className="flex flex-wrap gap-3">
                <span>{localizedName(extra.name, i18n.language) ?? ''}</span>
                <span>{formatMoney(extra.price, product.currency, i18n.language)}</span>
                <Badge tone={extra.isAvailable ? 'success' : 'neutral'}>
                  {extra.isAvailable ? t('admin.common.available') : t('admin.common.unavailable')}
                </Badge>
              </li>
            ))}
          </ul>
        </Card>
      ) : null}

      {product.approvalState === 'Pending' ? (
        <Card title={t('admin.products.review')}>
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
                  api.post(`/admin/products/${product.id}/approve`, {
                    body: {
                      version: product.version,
                      names: translationsPayload(names),
                      descriptions: translationsPayload(descriptions),
                      features: product.features,
                    },
                  }),
                )
              }
            >
              {t('admin.common.approve')}
            </Button>
            <ConfirmAction
              label={t('admin.common.reject')}
              title={t('admin.products.rejectTitle')}
              reason="required"
              danger
              pending={action.pending}
              onConfirm={(reason) =>
                action.run(() =>
                  api.post(`/admin/products/${product.id}/reject`, {
                    body: { version: product.version, reason },
                  }),
                )
              }
            />
          </div>
        </Card>
      ) : null}
    </>
  );
}
