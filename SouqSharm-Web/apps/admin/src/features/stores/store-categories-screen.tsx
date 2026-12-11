import { Button, Checkbox } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import {
  CAPABILITIES,
  PERMISSIONS,
  capabilityFlags,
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
  TextField,
  TranslationsFields,
  useAction,
} from '../shared/ui';
import { createdIdSchema, fetchStoreCategories, type StoreCategory } from './stores-api';

export function StoreCategoriesScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.stores} resourceKey="admin.storeCategories.resource">
      <StoreCategories />
    </AdminScreen>
  );
}

function CapabilityPicker({
  value,
  onChange,
}: {
  value: number;
  onChange: (value: number) => void;
}) {
  const { t } = useTranslation();
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="text-sm font-semibold">
        {t('admin.storeCategories.defaultCapabilities')}
      </legend>
      <div className="flex flex-wrap gap-4">
        {CAPABILITIES.map((capability) => (
          <label key={capability.key} className="flex items-center gap-2 text-sm">
            <Checkbox
              checked={(value & capability.flag) === capability.flag}
              onCheckedChange={(checked) =>
                onChange(checked === true ? value | capability.flag : value & ~capability.flag)
              }
            />
            {t(`admin.capabilities.${capability.key}`)}
          </label>
        ))}
      </div>
    </fieldset>
  );
}

function StoreCategories() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'store-categories']]);
  const query = useQuery({
    queryKey: ['admin', 'store-categories'],
    queryFn: ({ signal }) => fetchStoreCategories(api, signal),
  });
  const [slug, setSlug] = useState('');
  const [names, setNames] = useState<Translations>({ ar: '', en: '', ru: '' });
  const [allowsDirectContact, setAllowsDirectContact] = useState(false);
  const [defaultCapabilities, setDefaultCapabilities] = useState(1);

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.storeCategories.title" introKey="admin.storeCategories.intro" />
      <ActionFeedback action={action} />
      <Card title={t('admin.storeCategories.create')}>
        <form
          className="flex flex-col gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void (async () => {
              const ok = await action.run(() =>
                api.post('/admin/store-categories', {
                  body: {
                    slug: slug.trim(),
                    names: translationsPayload(names),
                    allowsDirectContact,
                    defaultCapabilities,
                  },
                  schema: createdIdSchema,
                }),
              );
              if (ok) {
                setSlug('');
                setNames({ ar: '', en: '', ru: '' });
              }
            })();
          }}
        >
          <TextField
            label={t('admin.common.slug')}
            value={slug}
            onChange={setSlug}
            required
            dir="ltr"
          />
          <TranslationsFields legend={t('admin.common.names')} names={names} onNames={setNames} />
          <label className="flex items-center gap-2 text-sm font-semibold">
            <Checkbox
              checked={allowsDirectContact}
              onCheckedChange={(value) => setAllowsDirectContact(value === true)}
            />
            {t('admin.storeCategories.allowsDirectContact')}
          </label>
          <CapabilityPicker value={defaultCapabilities} onChange={setDefaultCapabilities} />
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
        resourceKey="admin.storeCategories.resource"
        permission={PERMISSIONS.stores}
        isEmpty={(items) => items.length === 0}
      >
        {(items) => (
          <div className="flex flex-col gap-3">
            {items.map((category) => (
              <CategoryRow key={category.id} category={category} language={i18n.language} />
            ))}
          </div>
        )}
      </QueryState>
    </section>
  );
}

function CategoryRow({ category, language }: { category: StoreCategory; language: string }) {
  const { t } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'store-categories']]);
  const [names, setNames] = useState<Translations>(() => translationsFrom(category.name));
  const [allowsDirectContact, setAllowsDirectContact] = useState(category.allowsDirectContact);
  const [defaultCapabilities, setDefaultCapabilities] = useState(category.defaultCapabilities);
  const flags = capabilityFlags(category.defaultCapabilities);

  return (
    <Card title={`${localizedName(category.name, language) ?? category.slug} (${category.slug})`}>
      <ActionFeedback action={action} />
      <p className="text-sm text-muted">
        {flags.map((flag) => t(`admin.capabilities.${flag}`)).join('، ') || t('admin.common.none')}
      </p>
      <form
        className="flex flex-col gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(() =>
            api.put(`/admin/store-categories/${category.id}`, {
              body: {
                names: translationsPayload(names),
                allowsDirectContact,
                defaultCapabilities,
              },
            }),
          );
        }}
      >
        <TranslationsFields legend={t('admin.common.names')} names={names} onNames={setNames} />
        <label className="flex items-center gap-2 text-sm font-semibold">
          <Checkbox
            checked={allowsDirectContact}
            onCheckedChange={(value) => setAllowsDirectContact(value === true)}
          />
          {t('admin.storeCategories.allowsDirectContact')}
        </label>
        <CapabilityPicker value={defaultCapabilities} onChange={setDefaultCapabilities} />
        <div>
          <Button type="submit" variant="secondary" disabled={action.pending}>
            {t('admin.common.save')}
          </Button>
        </div>
      </form>
    </Card>
  );
}
