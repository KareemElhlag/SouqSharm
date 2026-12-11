import { Button, Checkbox } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import { CAPABILITIES, localizedName } from '../shared/admin-api';
import { Card, SelectField, TextField, type ActionState } from '../shared/ui';
import { fetchStoreCategories, stockSyncSchema, type StoreDetails } from './stores-api';

export function SettingsCard({
  store,
  action,
  put,
}: {
  store: StoreDetails;
  action: ActionState;
  put: (path: string, body: unknown) => () => Promise<unknown>;
}) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const base = `/admin/stores/${store.id}`;
  const [capabilities, setCapabilities] = useState(store.capabilities);
  const [currency, setCurrency] = useState(store.currency);
  const [categoryId, setCategoryId] = useState(store.categoryId);
  const [phone, setPhone] = useState(store.directContact?.phone ?? '');
  const [contactAddress, setContactAddress] = useState(store.directContact?.address ?? '');
  const [latitude, setLatitude] = useState(store.location ? String(store.location.latitude) : '');
  const [longitude, setLongitude] = useState(
    store.location ? String(store.location.longitude) : '',
  );
  const [address, setAddress] = useState(store.location?.address ?? '');
  const [addressPublished, setAddressPublished] = useState(store.addressPublished ?? false);
  const categories = useQuery({
    queryKey: ['admin', 'store-categories'],
    queryFn: ({ signal }) => fetchStoreCategories(api, signal),
  });

  return (
    <Card title={t('admin.storeDetail.settings')}>
      <fieldset className="flex flex-col gap-2">
        <legend className="text-sm font-semibold">{t('admin.storeDetail.capabilities')}</legend>
        <div className="flex flex-wrap gap-4">
          {CAPABILITIES.map((capability) => {
            const checked = (capabilities & capability.flag) === capability.flag;
            return (
              <label key={capability.key} className="flex items-center gap-2 text-sm">
                <Checkbox
                  checked={checked}
                  onCheckedChange={(value) =>
                    setCapabilities(
                      value === true
                        ? capabilities | capability.flag
                        : capabilities & ~capability.flag,
                    )
                  }
                />
                {t(`admin.capabilities.${capability.key}`)}
              </label>
            );
          })}
        </div>
        <div>
          <Button
            variant="secondary"
            disabled={action.pending}
            onClick={() => void action.run(put(`${base}/capabilities`, { capabilities }))}
          >
            {t('admin.storeDetail.saveCapabilities')}
          </Button>
        </div>
      </fieldset>

      <div className="flex flex-wrap items-end gap-3">
        <label className="flex items-center gap-2 text-sm font-semibold">
          <Checkbox
            checked={store.allows360Media}
            onCheckedChange={(value) =>
              void action.run(put(`${base}/360-media`, { allowed: value === true }))
            }
          />
          {t('admin.storeDetail.allows360')}
        </label>
        <label className="flex items-center gap-2 text-sm font-semibold">
          <Checkbox
            checked={addressPublished}
            onCheckedChange={(value) => setAddressPublished(value === true)}
          />
          {t('admin.storeDetail.addressPublished')}
        </label>
        <Button
          variant="secondary"
          disabled={action.pending}
          onClick={() =>
            void action.run(put(`${base}/address-visibility`, { published: addressPublished }))
          }
        >
          {t('admin.common.save')}
        </Button>
      </div>

      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(put(`${base}/category`, { categoryId }));
        }}
      >
        <SelectField
          label={t('admin.storeDetail.category')}
          value={categoryId}
          options={(categories.data ?? []).map((category) => ({
            value: category.id,
            label: localizedName(category.name, i18n.language) ?? category.slug,
          }))}
          onChange={setCategoryId}
        />
        <Button type="submit" variant="secondary" disabled={action.pending}>
          {t('admin.common.save')}
        </Button>
      </form>

      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(put(`${base}/currency`, { currency: currency.trim().toUpperCase() }));
        }}
      >
        <TextField
          label={t('admin.common.currency')}
          value={currency}
          onChange={setCurrency}
          required
          dir="ltr"
          maxLength={3}
        />
        <Button type="submit" variant="secondary" disabled={action.pending}>
          {t('admin.common.save')}
        </Button>
      </form>

      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(
            put(`${base}/direct-contact`, {
              phone: phone.trim() || null,
              address: contactAddress.trim() || null,
            }),
          );
        }}
      >
        <TextField
          label={t('admin.storeDetail.contactPhone')}
          value={phone}
          onChange={setPhone}
          dir="ltr"
        />
        <TextField
          label={t('admin.storeDetail.contactAddress')}
          value={contactAddress}
          onChange={setContactAddress}
        />
        <Button type="submit" variant="secondary" disabled={action.pending}>
          {t('admin.common.save')}
        </Button>
      </form>

      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void action.run(
            put(`${base}/location`, {
              latitude: latitude.trim() === '' ? null : Number(latitude),
              longitude: longitude.trim() === '' ? null : Number(longitude),
              address: address.trim() || null,
            }),
          );
        }}
      >
        <TextField
          label={t('admin.storeDetail.latitude')}
          value={latitude}
          onChange={setLatitude}
          dir="ltr"
          type="number"
        />
        <TextField
          label={t('admin.storeDetail.longitude')}
          value={longitude}
          onChange={setLongitude}
          dir="ltr"
          type="number"
        />
        <TextField label={t('admin.common.address')} value={address} onChange={setAddress} />
        <Button type="submit" variant="secondary" disabled={action.pending}>
          {t('admin.common.save')}
        </Button>
      </form>
    </Card>
  );
}

export function InventorySyncCard({ storeId, action }: { storeId: string; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [source, setSource] = useState('');
  const [result, setResult] = useState<string | null>(null);
  return (
    <Card title={t('admin.storeDetail.inventorySync')}>
      <p className="text-sm text-muted">{t('admin.storeDetail.inventorySyncHint')}</p>
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          void (async () => {
            const ok = await action.run(async () => {
              const synced = await api.post(`/admin/stores/${storeId}/inventory-sync`, {
                body: { source: source.trim() },
                schema: stockSyncSchema,
              });
              setResult(
                t('admin.storeDetail.inventorySyncResult', {
                  lines: synced.lines,
                  changed: synced.productsChanged,
                }),
              );
            });
            if (!ok) setResult(null);
          })();
        }}
      >
        <TextField
          label={t('admin.storeDetail.inventorySource')}
          value={source}
          onChange={setSource}
          required
          dir="ltr"
        />
        <Button type="submit" disabled={action.pending || source.trim() === ''}>
          {t('admin.storeDetail.syncNow')}
        </Button>
      </form>
      {result ? <p className="text-sm">{result}</p> : null}
    </Card>
  );
}
