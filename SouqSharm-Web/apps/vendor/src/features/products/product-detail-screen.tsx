import { Alert, Badge, Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  featuresFromText,
  featuresToText,
  formatMoney,
  localizedName,
  parseNumber,
} from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  ConfirmAction,
  DetailRow,
  PageTitle,
  QueryState,
  RejectionReason,
  SelectField,
  StatusBadge,
  TextAreaField,
  TextField,
  VendorScreen,
  useAction,
  type ActionState,
} from '../shared/ui';
import { fetchMyProduct, fetchProductCategories, type ProductDetails } from './products-api';
import { flattenCategories } from './products-screen';
import { ExtrasSection, MediaSection, VariantsSection } from './product-parts';
import { StockSection } from './product-stock';

export function ProductDetailScreen() {
  return (
    <VendorScreen resourceKey="vendor.products.detailResource">
      <ProductDetail />
    </VendorScreen>
  );
}

function ProductDetail() {
  const { t } = useTranslation();
  const api = useApi();
  const { id = '' } = useParams();
  const action = useAction([
    ['vendor', 'product', id],
    ['vendor', 'products'],
    ['vendor', 'dashboard'],
    ['vendor', 'files'],
  ]);
  const query = useQuery({
    queryKey: ['vendor', 'product', id],
    queryFn: ({ signal }) => fetchMyProduct(api, id, signal),
  });

  return (
    <section className="flex flex-col gap-4">
      <Link to="/products" className="text-sm font-semibold text-primary underline">
        {t('vendor.products.backToProducts')}
      </Link>
      <PageTitle titleKey="vendor.products.editTitle" />
      <ActionFeedback action={action} />
      <QueryState query={query} resourceKey="vendor.products.detailResource">
        {(product) => <ProductBody product={product} action={action} />}
      </QueryState>
    </section>
  );
}

function ProductBody({ product, action }: { product: ProductDetails; action: ActionState }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const name = localizedName(product.name, i18n.language) ?? product.id;

  return (
    <div className="flex flex-col gap-4">
      <Card title={name}>
        <div className="flex flex-wrap items-center gap-2">
          <StatusBadge status={product.approvalState} />
          {product.isArchived ? <Badge tone="neutral">{t('vendor.status.Archived')}</Badge> : null}
        </div>
        <RejectionReason reason={product.rejectionReason} />
        <Alert tone="info" role="status">
          {t('vendor.common.pendingHint')}
        </Alert>
        <DetailRow label={t('vendor.common.price')}>
          {formatMoney(product.price, product.currency, i18n.language)}
        </DetailRow>
        <DetailRow label={t('vendor.products.totalStock')}>{product.totalStock}</DetailRow>
        <DetailRow label={t('vendor.common.sourceLanguage')}>
          {t(`language.${product.sourceLanguage}`, product.sourceLanguage)}
        </DetailRow>
        {product.sku ? <DetailRow label={t('vendor.common.sku')}>{product.sku}</DetailRow> : null}
        {product.barcode ? (
          <DetailRow label={t('vendor.common.barcode')}>{product.barcode}</DetailRow>
        ) : null}
        <div className="flex flex-wrap gap-2">
          {!product.isArchived ? (
            <ConfirmAction
              label={t('vendor.products.archive')}
              title={t('vendor.products.archiveTitle')}
              description={t('vendor.products.archiveHint')}
              danger
              pending={action.pending}
              onConfirm={() =>
                action.run(() => api.post(`/merchant/products/${product.id}/archive`))
              }
            />
          ) : (
            <ConfirmAction
              label={t('vendor.products.unarchive')}
              title={t('vendor.products.unarchiveTitle')}
              description={t('vendor.products.unarchiveHint')}
              pending={action.pending}
              onConfirm={() =>
                action.run(() => api.post(`/merchant/products/${product.id}/unarchive`))
              }
            />
          )}
        </div>
      </Card>
      <EditForm product={product} action={action} />
      <VariantsSection product={product} action={action} />
      <ExtrasSection product={product} action={action} />
      <MediaSection product={product} action={action} />
      <StockSection product={product} action={action} />
    </div>
  );
}

function EditForm({ product, action }: { product: ProductDetails; action: ActionState }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const categories = useQuery({
    queryKey: ['vendor', 'product-categories'],
    queryFn: ({ signal }) => fetchProductCategories(api, signal),
  });
  const [categoryId, setCategoryId] = useState(product.categoryId);
  const [name, setName] = useState(product.name[product.sourceLanguage] ?? '');
  const [description, setDescription] = useState(
    product.description?.[product.sourceLanguage] ?? '',
  );
  const [features, setFeatures] = useState(
    featuresToText(product.features, product.sourceLanguage),
  );
  const [price, setPrice] = useState(String(product.price));
  const [barcode, setBarcode] = useState(product.barcode ?? '');
  const [sku, setSku] = useState(product.sku ?? '');
  const priceValue = parseNumber(price);
  const valid = Boolean(name.trim()) && priceValue !== null && priceValue > 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    await action.run(() =>
      api.put(`/merchant/products/${product.id}`, {
        body: {
          categoryId,
          name: name.trim(),
          description: description.trim() || null,
          features: featuresFromText(features),
          price: priceValue,
          barcode: barcode.trim() || null,
          sku: sku.trim() || null,
        },
      }),
    );
  }

  const options = flattenCategories(categories.data ?? [], i18n.language);
  const known = options.some((option) => option.value === categoryId);

  return (
    <Card title={t('vendor.products.editTitle')}>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <SelectField
          label={t('vendor.common.category')}
          value={categoryId}
          options={known ? options : [{ value: categoryId, label: categoryId }, ...options]}
          onChange={setCategoryId}
        />
        <TextField label={t('vendor.common.name')} value={name} required onChange={setName} />
        <TextAreaField
          label={t('vendor.common.description')}
          value={description}
          onChange={setDescription}
        />
        <TextAreaField
          label={t('vendor.common.features')}
          value={features}
          hint={t('vendor.common.featuresHint')}
          onChange={setFeatures}
        />
        <TextField
          label={t('vendor.common.price')}
          value={price}
          type="number"
          step="any"
          min="0"
          dir="ltr"
          required
          onChange={setPrice}
        />
        <TextField
          label={t('vendor.common.barcode')}
          value={barcode}
          dir="ltr"
          onChange={setBarcode}
        />
        <TextField label={t('vendor.common.sku')} value={sku} dir="ltr" onChange={setSku} />
        <Button type="submit" pending={action.pending} disabled={!valid}>
          {t('vendor.common.save')}
        </Button>
      </form>
    </Card>
  );
}
