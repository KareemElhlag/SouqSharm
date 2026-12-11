import { Alert, Badge, Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import { uploadFile } from '../files/files-api';
import {
  LANGUAGES,
  capabilityFlags,
  formatDate,
  localizedName,
  parseInteger,
  parseNumber,
} from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  ConfirmAction,
  DetailRow,
  FileField,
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
import { fetchMyStore, type StoreDetails, type StoreMedia } from './store-api';

export function StoreScreen() {
  return (
    <VendorScreen resourceKey="vendor.store.resource">
      <Store />
    </VendorScreen>
  );
}

function Store() {
  const api = useApi();
  const action = useAction([
    ['vendor', 'store'],
    ['vendor', 'dashboard'],
    ['vendor', 'files'],
  ]);
  const query = useQuery({
    queryKey: ['vendor', 'store'],
    queryFn: ({ signal }) => fetchMyStore(api, signal),
    // 404 here means "no store linked yet", a state of its own, not a failure to retry.
    retry: false,
  });

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.store.title" introKey="vendor.store.intro" />
      <ActionFeedback action={action} />
      <QueryState query={query} resourceKey="vendor.store.resource">
        {(store) => <StoreBody store={store} action={action} />}
      </QueryState>
    </section>
  );
}

function StoreBody({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t, i18n } = useTranslation();
  const name = localizedName(store.name, i18n.language);
  const description = localizedName(store.description, i18n.language);
  const capabilities = capabilityFlags(store.capabilities);

  return (
    <div className="flex flex-col gap-4">
      <Card title={name ?? t('vendor.store.title')}>
        <DetailRow label={t('vendor.dashboard.storeNumber')}>{store.storeNumber}</DetailRow>
        <DetailRow label={t('vendor.common.status')}>
          <StatusBadge status={store.status} />
        </DetailRow>
        {store.pendingRevisionId ? (
          <Alert tone="warning" role="status">
            {t('vendor.store.pendingRevision')}
          </Alert>
        ) : null}
      </Card>

      <Card title={t('vendor.store.settingsTitle')}>
        <p className="text-sm text-muted">{t('vendor.store.settingsHint')}</p>
        <DetailRow label={t('vendor.common.currency')}>{store.currency}</DetailRow>
        <DetailRow label={t('vendor.store.capabilities')}>
          {capabilities.length === 0
            ? t('vendor.common.none')
            : capabilities.map((key) => (
                <Badge key={key} tone="info">
                  {t(`vendor.capabilities.${key}`)}
                </Badge>
              ))}
        </DetailRow>
        <DetailRow label={t('vendor.store.allows360')}>
          {store.allows360Media ? t('vendor.common.yes') : t('vendor.common.no')}
        </DetailRow>
        <DetailRow label={t('vendor.store.addressPublished')}>
          {store.addressPublished ? t('vendor.common.yes') : t('vendor.common.no')}
        </DetailRow>
        <DetailRow label={t('vendor.store.directContact')}>
          {store.directContact
            ? `${store.directContact.phone} — ${store.directContact.address}`
            : t('vendor.common.none')}
        </DetailRow>
      </Card>

      <ProfileForm
        approvedName={name ?? ''}
        approvedDescription={description ?? ''}
        action={action}
      />
      <LocationForm store={store} action={action} />
      <MediaSection store={store} action={action} />

      {store.statusHistory.length > 0 ? (
        <Card title={t('vendor.store.statusHistory')}>
          <ul className="flex flex-col gap-2 text-sm">
            {store.statusHistory.map((entry, index) => (
              <li key={`${entry.atUtc}-${index}`} className="flex flex-wrap items-center gap-2">
                <StatusBadge status={entry.from} /> → <StatusBadge status={entry.to} />
                <span className="text-muted">{formatDate(entry.atUtc, i18n.language)}</span>
                {entry.reason ? <span>{entry.reason}</span> : null}
              </li>
            ))}
          </ul>
        </Card>
      ) : null}
    </div>
  );
}

function ProfileForm({
  approvedName,
  approvedDescription,
  action,
}: {
  approvedName: string;
  approvedDescription: string;
  action: ActionState;
}) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [language, setLanguage] = useState<string>(
    LANGUAGES.includes(i18n.language as (typeof LANGUAGES)[number]) ? i18n.language : 'ar',
  );
  const [name, setName] = useState(approvedName);
  const [description, setDescription] = useState(approvedDescription);

  async function submit(event: FormEvent) {
    event.preventDefault();
    await action.run(() =>
      api.put('/merchant/store/profile', {
        body: {
          sourceLanguage: language,
          name: name.trim(),
          description: description.trim() || null,
        },
      }),
    );
  }

  return (
    <Card title={t('vendor.store.profileTitle')}>
      <DetailRow label={t('vendor.store.approvedName')}>
        {approvedName || t('vendor.common.none')}
      </DetailRow>
      <DetailRow label={t('vendor.store.approvedDescription')}>
        {approvedDescription || t('vendor.common.none')}
      </DetailRow>
      <p className="text-sm text-muted">{t('vendor.store.profileHint')}</p>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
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
        <Button type="submit" pending={action.pending} disabled={!name.trim()}>
          {t('vendor.store.submitProfile')}
        </Button>
      </form>
    </Card>
  );
}

function LocationForm({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [latitude, setLatitude] = useState(store.location ? String(store.location.latitude) : '');
  const [longitude, setLongitude] = useState(
    store.location ? String(store.location.longitude) : '',
  );
  const [address, setAddress] = useState(store.location?.address ?? '');
  const lat = parseNumber(latitude);
  const lng = parseNumber(longitude);
  const valid =
    (latitude.trim() === '' && longitude.trim() === '') || (lat !== null && lng !== null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    await action.run(() =>
      api.put('/merchant/store/location', {
        body: { latitude: lat, longitude: lng, address: address.trim() || null },
      }),
    );
  }

  return (
    <Card title={t('vendor.store.locationTitle')}>
      <p className="text-sm text-muted">{t('vendor.store.locationHint')}</p>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <TextField
          label={t('vendor.store.latitude')}
          value={latitude}
          type="number"
          step="any"
          dir="ltr"
          onChange={setLatitude}
        />
        <TextField
          label={t('vendor.store.longitude')}
          value={longitude}
          type="number"
          step="any"
          dir="ltr"
          onChange={setLongitude}
        />
        <TextField label={t('vendor.store.address')} value={address} onChange={setAddress} />
        <Button type="submit" pending={action.pending} disabled={!valid}>
          {t('vendor.store.saveLocation')}
        </Button>
      </form>
    </Card>
  );
}

function MediaSection({ store, action }: { store: StoreDetails; action: ActionState }) {
  const { t } = useTranslation();
  return (
    <Card title={t('vendor.store.mediaTitle')}>
      <p className="text-sm text-muted">{t('vendor.store.mediaHint')}</p>
      {store.media.length === 0 ? (
        <p className="text-sm text-muted">{t('vendor.store.noMedia')}</p>
      ) : (
        <ul className="flex flex-col gap-3">
          {store.media.map((media) => (
            <MediaRow key={media.id} media={media} action={action} />
          ))}
        </ul>
      )}
      <AddMediaForm action={action} />
    </Card>
  );
}

function MediaRow({ media, action }: { media: StoreMedia; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [file, setFile] = useState<File | null>(null);
  const [kind, setKind] = useState(media.kind);
  const [sortOrder, setSortOrder] = useState(String(media.sortOrder));

  async function replace(event: FormEvent) {
    event.preventDefault();
    const order = parseInteger(sortOrder);
    if (order === null || order < 0) return;
    await action.run(async () => {
      // Updating without a new file keeps the current key; with one, upload first then claim it.
      const fileKey = file ? (await uploadFile(api, file, 'store-media')).key : media.fileKey;
      await api.put(`/merchant/store/media/${media.id}`, {
        body: { fileKey, kind, role: media.role, sortOrder: order },
      });
    });
    setFile(null);
  }

  return (
    <li className="flex flex-col gap-2 rounded-md border border-border p-3">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        {media.url ? (
          <img src={media.url} alt="" className="h-14 w-14 rounded-md object-cover" />
        ) : null}
        <Badge tone="info">{t(`vendor.store.${media.role}`, media.role)}</Badge>
        <span>{t(`vendor.common.${media.kind === 'panorama360' ? 'panorama360' : 'image'}`)}</span>
        <StatusBadge status={media.state} />
        <span className="text-muted">
          {t('vendor.common.sortOrder')}: {media.sortOrder}
        </span>
      </div>
      <RejectionReason reason={media.rejectionReason} />
      <form onSubmit={(event) => void replace(event)} className="flex flex-wrap items-end gap-3">
        <FileField
          label={t('vendor.store.updateMedia')}
          accept="image/jpeg,image/png,image/webp"
          hint={t('vendor.common.uploadHint')}
          onChange={setFile}
        />
        <SelectField
          label={t('vendor.common.kind')}
          value={kind}
          options={[
            { value: 'image', label: t('vendor.common.image') },
            { value: 'panorama360', label: t('vendor.common.panorama360') },
          ]}
          onChange={setKind}
        />
        <TextField
          label={t('vendor.common.sortOrder')}
          value={sortOrder}
          type="number"
          min="0"
          dir="ltr"
          onChange={setSortOrder}
        />
        <Button type="submit" variant="secondary" pending={action.pending}>
          {t('vendor.common.save')}
        </Button>
        <ConfirmAction
          label={t('vendor.store.removeMedia')}
          title={t('vendor.store.removeMediaTitle')}
          description={t('vendor.store.removeMediaHint')}
          danger
          pending={action.pending}
          onConfirm={() => action.run(() => api.delete(`/merchant/store/media/${media.id}`))}
        />
      </form>
    </li>
  );
}

function AddMediaForm({ action }: { action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [file, setFile] = useState<File | null>(null);
  const [kind, setKind] = useState('image');
  const [role, setRole] = useState('gallery');
  const [sortOrder, setSortOrder] = useState('0');

  async function submit(event: FormEvent) {
    event.preventDefault();
    const order = parseInteger(sortOrder);
    if (!file || order === null || order < 0) return;
    const ok = await action.run(async () => {
      const uploaded = await uploadFile(api, file, 'store-media');
      await api.post('/merchant/store/media', {
        body: { fileKey: uploaded.key, kind, role, sortOrder: order },
      });
    });
    if (ok) setFile(null);
  }

  return (
    <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
      <FileField
        label={t('vendor.common.upload')}
        accept="image/jpeg,image/png,image/webp"
        hint={t('vendor.common.uploadHint')}
        onChange={setFile}
      />
      <SelectField
        label={t('vendor.store.role')}
        value={role}
        options={[
          { value: 'logo', label: t('vendor.store.logo') },
          { value: 'cover', label: t('vendor.store.cover') },
          { value: 'gallery', label: t('vendor.store.gallery') },
        ]}
        onChange={setRole}
      />
      <SelectField
        label={t('vendor.common.kind')}
        value={kind}
        options={[
          { value: 'image', label: t('vendor.common.image') },
          { value: 'panorama360', label: t('vendor.common.panorama360') },
        ]}
        onChange={setKind}
      />
      <TextField
        label={t('vendor.common.sortOrder')}
        value={sortOrder}
        type="number"
        min="0"
        dir="ltr"
        onChange={setSortOrder}
      />
      <Button type="submit" pending={action.pending} disabled={!file}>
        {t('vendor.store.addMedia')}
      </Button>
    </form>
  );
}
