import { Badge, Button, Checkbox } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import {
  PERMISSIONS,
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
  PageTitle,
  QueryState,
  SelectField,
  TextField,
  TranslationsFields,
  useAction,
} from '../shared/ui';
import { fetchProductCategories, type ProductCategoryNode } from './catalog-api';
import { createdIdSchema } from '../stores/stores-api';

export function ProductCategoriesScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.catalog} resourceKey="admin.productCategories.resource">
      <ProductCategories />
    </AdminScreen>
  );
}

function flatten(
  nodes: ProductCategoryNode[],
  depth = 0,
): { node: ProductCategoryNode; depth: number }[] {
  return nodes.flatMap((node) => [{ node, depth }, ...flatten(node.children, depth + 1)]);
}

function ProductCategories() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'product-categories']]);
  const query = useQuery({
    queryKey: ['admin', 'product-categories'],
    queryFn: ({ signal }) => fetchProductCategories(api, signal),
  });
  const [slug, setSlug] = useState('');
  const [names, setNames] = useState<Translations>({ ar: '', en: '', ru: '' });
  const [parentId, setParentId] = useState('');
  const flat = flatten(query.data ?? []);

  return (
    <section className="flex flex-col gap-4">
      <PageTitle
        titleKey="admin.productCategories.title"
        introKey="admin.productCategories.intro"
      />
      <ActionFeedback action={action} />
      <Card title={t('admin.productCategories.create')}>
        <form
          className="flex flex-col gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void (async () => {
              const ok = await action.run(() =>
                api.post('/admin/product-categories', {
                  body: {
                    slug: slug.trim(),
                    names: translationsPayload(names),
                    parentId: parentId || null,
                  },
                  schema: createdIdSchema,
                }),
              );
              if (ok) {
                setSlug('');
                setNames({ ar: '', en: '', ru: '' });
                setParentId('');
              }
            })();
          }}
        >
          <div className="flex flex-wrap gap-3">
            <TextField
              label={t('admin.common.slug')}
              value={slug}
              onChange={setSlug}
              required
              dir="ltr"
            />
            <SelectField
              label={t('admin.productCategories.parent')}
              value={parentId}
              options={[
                { value: '', label: t('admin.productCategories.noParent') },
                ...flat.map(({ node }) => ({
                  value: node.id,
                  label: localizedName(node.name, i18n.language) ?? node.slug,
                })),
              ]}
              onChange={setParentId}
            />
          </div>
          <TranslationsFields legend={t('admin.common.names')} names={names} onNames={setNames} />
          <div>
            <Button
              type="submit"
              disabled={action.pending || !slug.trim() || !hasAnyTranslation(names)}
            >
              {t('admin.common.create')}
            </Button>
          </div>
        </form>
      </Card>

      <QueryState
        query={query}
        resourceKey="admin.productCategories.resource"
        permission={PERMISSIONS.catalog}
        isEmpty={(items) => items.length === 0}
      >
        {() => (
          <div className="flex flex-col gap-3">
            {flat.map(({ node, depth }) => (
              <div key={node.id} className={['', 'ps-6', 'ps-12', 'ps-18'][Math.min(depth, 3)]}>
                <CategoryRow node={node} language={i18n.language} />
              </div>
            ))}
          </div>
        )}
      </QueryState>
    </section>
  );
}

function CategoryRow({ node, language }: { node: ProductCategoryNode; language: string }) {
  const { t } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'product-categories']]);
  const [names, setNames] = useState<Translations>(() => translationsFrom(node.name));
  const [isActive, setIsActive] = useState(node.isActive);

  return (
    <Card title={`${localizedName(node.name, language) ?? node.slug} (${node.slug})`}>
      <ActionFeedback action={action} />
      <Badge tone={node.isActive ? 'success' : 'neutral'}>
        {node.isActive ? t('admin.common.active') : t('admin.common.inactive')}
      </Badge>
      <form
        className="flex flex-col gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(() =>
            api.put(`/admin/product-categories/${node.id}`, {
              body: { names: translationsPayload(names), isActive },
            }),
          );
        }}
      >
        <TranslationsFields legend={t('admin.common.names')} names={names} onNames={setNames} />
        <label className="flex items-center gap-2 text-sm font-semibold">
          <Checkbox checked={isActive} onCheckedChange={(value) => setIsActive(value === true)} />
          {t('admin.common.active')}
        </label>
        <div>
          <Button type="submit" variant="secondary" disabled={action.pending}>
            {t('admin.common.save')}
          </Button>
        </div>
      </form>
    </Card>
  );
}
