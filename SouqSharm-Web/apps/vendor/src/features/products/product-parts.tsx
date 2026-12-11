import { Badge, Button } from '@souqsharm/ui';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import { uploadFile } from '../files/files-api';
import { formatMoney, localizedName, parseInteger, parseNumber } from '../shared/vendor-api';
import {
  Card,
  CheckboxField,
  ConfirmAction,
  FileField,
  SelectField,
  TextField,
  type ActionState,
} from '../shared/ui';
import type { ProductDetails } from './products-api';

type Variant = ProductDetails['variants'][number];
type Extra = ProductDetails['extras'][number];

export function VariantsSection({
  product,
  action,
}: {
  product: ProductDetails;
  action: ActionState;
}) {
  const { t } = useTranslation();
  return (
    <Card title={t('vendor.products.variantsTitle')}>
      {product.variants.length === 0 ? (
        <p className="text-sm text-muted">{t('vendor.products.noVariants')}</p>
      ) : (
        <ul className="flex flex-col gap-3">
          {product.variants.map((variant) => (
            <VariantRow key={variant.id} product={product} variant={variant} action={action} />
          ))}
        </ul>
      )}
      <AddVariantForm product={product} action={action} />
    </Card>
  );
}

function VariantRow({
  product,
  variant,
  action,
}: {
  product: ProductDetails;
  variant: Variant;
  action: ActionState;
}) {
  const { t } = useTranslation();
  const api = useApi();
  const [color, setColor] = useState(variant.color ?? '');
  const [size, setSize] = useState(variant.size ?? '');
  const [sku, setSku] = useState(variant.sku ?? '');
  const valid = Boolean(color.trim() || size.trim());

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    await action.run(() =>
      api.put(`/merchant/products/${product.id}/variants/${variant.id}`, {
        body: {
          color: color.trim() || null,
          size: size.trim() || null,
          sku: sku.trim() || null,
          initialStock: 0,
        },
      }),
    );
  }

  return (
    <li className="flex flex-col gap-2 rounded-md border border-border p-3">
      <p className="text-sm">
        {[variant.color, variant.size].filter(Boolean).join(' / ') || variant.id} —{' '}
        {t('vendor.common.stock')}: {variant.stock}
      </p>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <TextField label={t('vendor.products.variantColor')} value={color} onChange={setColor} />
        <TextField label={t('vendor.products.variantSize')} value={size} onChange={setSize} />
        <TextField label={t('vendor.common.sku')} value={sku} dir="ltr" onChange={setSku} />
        <Button type="submit" variant="secondary" pending={action.pending} disabled={!valid}>
          {t('vendor.products.editVariant')}
        </Button>
        <ConfirmAction
          label={t('vendor.products.removeVariant')}
          title={t('vendor.products.removeVariantTitle')}
          description={t('vendor.products.removeVariantHint')}
          danger
          pending={action.pending}
          onConfirm={() =>
            action.run(() => api.delete(`/merchant/products/${product.id}/variants/${variant.id}`))
          }
        />
      </form>
    </li>
  );
}

function AddVariantForm({ product, action }: { product: ProductDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [color, setColor] = useState('');
  const [size, setSize] = useState('');
  const [sku, setSku] = useState('');
  const [initialStock, setInitialStock] = useState('0');
  const stock = parseInteger(initialStock);
  const valid = Boolean(color.trim() || size.trim()) && stock !== null && stock >= 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    const ok = await action.run(() =>
      api.post(`/merchant/products/${product.id}/variants`, {
        body: {
          color: color.trim() || null,
          size: size.trim() || null,
          sku: sku.trim() || null,
          initialStock: stock,
        },
      }),
    );
    if (ok) {
      setColor('');
      setSize('');
      setSku('');
      setInitialStock('0');
    }
  }

  return (
    <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
      <TextField label={t('vendor.products.variantColor')} value={color} onChange={setColor} />
      <TextField label={t('vendor.products.variantSize')} value={size} onChange={setSize} />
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
        {t('vendor.products.addVariant')}
      </Button>
    </form>
  );
}

export function ExtrasSection({
  product,
  action,
}: {
  product: ProductDetails;
  action: ActionState;
}) {
  const { t } = useTranslation();
  return (
    <Card title={t('vendor.products.extrasTitle')}>
      {product.extras.length === 0 ? (
        <p className="text-sm text-muted">{t('vendor.products.noExtras')}</p>
      ) : (
        <ul className="flex flex-col gap-3">
          {product.extras.map((extra) => (
            <ExtraRow key={extra.id} product={product} extra={extra} action={action} />
          ))}
        </ul>
      )}
      <AddExtraForm product={product} action={action} />
    </Card>
  );
}

function ExtraRow({
  product,
  extra,
  action,
}: {
  product: ProductDetails;
  extra: Extra;
  action: ActionState;
}) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [name, setName] = useState(extra.name[product.sourceLanguage] ?? '');
  const [price, setPrice] = useState(String(extra.price));
  const [isAvailable, setIsAvailable] = useState(extra.isAvailable);
  const priceValue = parseNumber(price);
  const valid = Boolean(name.trim()) && priceValue !== null && priceValue >= 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    await action.run(() =>
      api.put(`/merchant/products/${product.id}/extras/${extra.id}`, {
        body: { name: name.trim(), price: priceValue, isAvailable },
      }),
    );
  }

  return (
    <li className="flex flex-col gap-2 rounded-md border border-border p-3">
      <p className="flex flex-wrap items-center gap-2 text-sm">
        {localizedName(extra.name, i18n.language) ?? extra.id} —{' '}
        {formatMoney(extra.price, product.currency, i18n.language)}
        <Badge tone={extra.isAvailable ? 'success' : 'neutral'}>
          {extra.isAvailable ? t('vendor.products.available') : t('vendor.products.unavailable')}
        </Badge>
      </p>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <TextField
          label={t('vendor.products.extraName')}
          value={name}
          required
          onChange={setName}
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
        <CheckboxField
          label={t('vendor.products.available')}
          checked={isAvailable}
          onChange={setIsAvailable}
        />
        <Button type="submit" variant="secondary" pending={action.pending} disabled={!valid}>
          {t('vendor.products.editExtra')}
        </Button>
        <ConfirmAction
          label={t('vendor.products.removeExtra')}
          title={t('vendor.products.removeExtraTitle')}
          danger
          pending={action.pending}
          onConfirm={() =>
            action.run(() => api.delete(`/merchant/products/${product.id}/extras/${extra.id}`))
          }
        />
      </form>
    </li>
  );
}

function AddExtraForm({ product, action }: { product: ProductDetails; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [name, setName] = useState('');
  const [price, setPrice] = useState('');
  const priceValue = parseNumber(price);
  const valid = Boolean(name.trim()) && priceValue !== null && priceValue >= 0;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    const ok = await action.run(() =>
      api.post(`/merchant/products/${product.id}/extras`, {
        body: { name: name.trim(), price: priceValue, isAvailable: true },
      }),
    );
    if (ok) {
      setName('');
      setPrice('');
    }
  }

  return (
    <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
      <TextField label={t('vendor.products.extraName')} value={name} required onChange={setName} />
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
      <Button type="submit" pending={action.pending} disabled={!valid}>
        {t('vendor.products.addExtra')}
      </Button>
    </form>
  );
}

export function MediaSection({
  product,
  action,
}: {
  product: ProductDetails;
  action: ActionState;
}) {
  const { t } = useTranslation();
  const api = useApi();
  const [file, setFile] = useState<File | null>(null);
  const [kind, setKind] = useState('image');
  const [sortOrder, setSortOrder] = useState('0');

  async function submit(event: FormEvent) {
    event.preventDefault();
    const order = parseInteger(sortOrder);
    if (!file || order === null || order < 0) return;
    const ok = await action.run(async () => {
      const uploaded = await uploadFile(api, file, 'product-media');
      await api.post(`/merchant/products/${product.id}/media`, {
        body: { fileKey: uploaded.key, kind, sortOrder: order },
      });
    });
    if (ok) setFile(null);
  }

  return (
    <Card title={t('vendor.products.mediaTitle')}>
      <p className="text-sm text-muted">{t('vendor.products.mediaHint')}</p>
      {product.media.length === 0 ? (
        <p className="text-sm text-muted">{t('vendor.products.noMedia')}</p>
      ) : (
        <ul className="flex flex-wrap gap-3">
          {product.media.map((media) => (
            <li
              key={media.fileKey}
              className="flex flex-col items-start gap-2 rounded-md border border-border p-3 text-sm"
            >
              {media.url ? (
                <img src={media.url} alt="" className="h-20 w-20 rounded-md object-cover" />
              ) : null}
              <span>
                {t(`vendor.common.${media.kind === 'panorama360' ? 'panorama360' : 'image'}`)} —{' '}
                {t('vendor.common.sortOrder')}: {media.sortOrder}
              </span>
              <ConfirmAction
                label={t('vendor.products.removeMedia')}
                title={t('vendor.products.removeMediaTitle')}
                danger
                pending={action.pending}
                onConfirm={() =>
                  action.run(() =>
                    api.delete(`/merchant/products/${product.id}/media`, {
                      query: { fileKey: media.fileKey },
                    }),
                  )
                }
              />
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <FileField
          label={t('vendor.common.upload')}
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
        <Button type="submit" pending={action.pending} disabled={!file}>
          {t('vendor.products.addMedia')}
        </Button>
      </form>
    </Card>
  );
}
