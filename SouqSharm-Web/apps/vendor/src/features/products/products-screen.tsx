import { Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  LANGUAGES,
  featuresFromText,
  formatDate,
  formatMoney,
  localizedName,
  pageFromParams,
  parseInteger,
  parseNumber,
} from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  PageTitle,
  Pager,
  QueryState,
  SelectField,
  StatusBadge,
  TextAreaField,
  TextField,
  VendorScreen,
  useAction,
} from '../shared/ui';
import {
  createdIdSchema,
  fetchMyProducts,
  fetchProductCategories,
  type ProductCategoryNode,
} from './products-api';

const STATES = ['', 'Pending', 'Approved', 'Rejected', 'Archived'] as const;

/** The category tree as indented picker options (parents stay selectable: the API decides). */
export function flattenCategories(
  nodes: readonly ProductCategoryNode[],
  language: string,
  depth = 0,
): { value: string; label: string }[] {
  return nodes.flatMap((node) => [
    {
      value: node.id,
      label: `${'— '.repeat(depth)}${localizedName(node.name, language) ?? node.slug}`,
    },
    ...flattenCategories(node.children, language, depth + 1),
  ]);
}

export function ProductsScreen() {
  return (
    <VendorScreen resourceKey="vendor.products.resource">
      <Products />
    </VendorScreen>
  );
}

function Products() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const state = params.get('state') ?? '';
  const page = pageFromParams(params);

  const query = useQuery({
    queryKey: ['vendor', 'products', { state, page }],
    queryFn: ({ signal }) => fetchMyProducts(api, { state, page }, signal),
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
      <PageTitle titleKey="vendor.products.title" introKey="vendor.products.intro" />
      <div className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3">
        <SelectField
          label={t('vendor.common.state')}
          value={state}
          options={STATES.map((value) => ({
            value,
            label: value === '' ? t('vendor.common.all') : t(`vendor.status.${value}`),
          }))}
          onChange={(value) => apply({ state: value })}
        />
      </div>
      <QueryState
        query={query}
        resourceKey="vendor.products.resource"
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
                    {(['name', 'price', 'stock', 'state', 'submitted'] as const).map((column) => (
                      <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                        {t(`vendor.products.columns.${column}`)}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((item) => (
                    <tr key={item.id} className="border-t border-border">
                      <td className="px-3 py-2">
                        <Link
                          to={`/products/${item.id}`}
                          className="font-semibold text-primary underline"
                        >
                          {item.name}
                        </Link>{' '}
                        {item.isArchived ? (
                          <Badge tone="neutral">{t('vendor.status.Archived')}</Badge>
                        ) : null}
                      </td>
                      <td className="px-3 py-2">
                        {formatMoney(item.price, item.currency, i18n.language)}
                      </td>
                      <td className="px-3 py-2">{item.totalStock}</td>
                      <td className="px-3 py-2">
                        <StatusBadge status={item.approvalState} />
                      </td>
                      <td className="px-3 py-2">
                        {formatDate(item.submittedAtUtc, i18n.language)}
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
      <CreateProductForm />
    </section>
  );
}

function CreateProductForm() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const navigate = useNavigate();
  const action = useAction([
    ['vendor', 'products'],
    ['vendor', 'dashboard'],
  ]);
  const categories = useQuery({
    queryKey: ['vendor', 'product-categories'],
    queryFn: ({ signal }) => fetchProductCategories(api, signal),
  });
  const [categoryId, setCategoryId] = useState('');
  const [language, setLanguage] = useState<string>(
    LANGUAGES.includes(i18n.language as (typeof LANGUAGES)[number]) ? i18n.language : 'ar',
  );
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [features, setFeatures] = useState('');
  const [price, setPrice] = useState('');
  const [barcode, setBarcode] = useState('');
  const [sku, setSku] = useState('');
  const [initialStock, setInitialStock] = useState('0');

  const options = flattenCategories(categories.data ?? [], i18n.language);
  const chosenCategory = categoryId || options[0]?.value || '';
  const priceValue = parseNumber(price);
  const stockValue = parseInteger(initialStock);
  const valid =
    Boolean(chosenCategory && name.trim()) &&
    priceValue !== null &&
    priceValue > 0 &&
    stockValue !== null &&
    stockValue >= 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    let createdId = '';
    const ok = await action.run(async () => {
      const created = await api.post('/merchant/products', {
        body: {
          categoryId: chosenCategory,
          sourceLanguage: language,
          name: name.trim(),
          description: description.trim() || null,
          features: featuresFromText(features),
          price: priceValue,
          barcode: barcode.trim() || null,
          sku: sku.trim() || null,
          initialStock: stockValue,
        },
        schema: createdIdSchema,
      });
      createdId = created.id;
    });
    if (ok && createdId) void navigate(`/products/${createdId}`);
  }

  return (
    <Card title={t('vendor.products.createTitle')}>
      <p className="text-sm text-muted">{t('vendor.products.createHint')}</p>
      <ActionFeedback action={action} />
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <SelectField
          label={t('vendor.common.category')}
          value={chosenCategory}
          options={options}
          onChange={setCategoryId}
        />
        <SelectField
          label={t('vendor.common.sourceLanguage')}
          value={language}
          options={LANGUAGES.map((code) => ({ value: code, label: t(`language.${code}`) }))}
          onChange={setLanguage}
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
        <TextField
          label={t('vendor.common.initialStock')}
          value={initialStock}
          type="number"
          min="0"
          dir="ltr"
          onChange={setInitialStock}
        />
        <Button type="submit" pending={action.pending} disabled={!valid}>
          {t('vendor.common.create')}
        </Button>
      </form>
    </Card>
  );
}
