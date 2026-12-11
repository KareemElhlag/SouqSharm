import { Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import {
  formatDate,
  pageFromParams,
  parseNumber,
  toLocalInput,
  toUtcIso,
} from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  ConfirmAction,
  PageTitle,
  Pager,
  QueryState,
  RejectionReason,
  SelectField,
  StatusBadge,
  TextField,
  VendorScreen,
  useAction,
  type ActionState,
} from '../shared/ui';
import { createdIdSchema, fetchMyProducts } from '../products/products-api';
import { fetchMyOffers, type OfferItem } from './offers-api';

export function OffersScreen() {
  return (
    <VendorScreen resourceKey="vendor.offers.resource">
      <Offers />
    </VendorScreen>
  );
}

function Offers() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([
    ['vendor', 'offers'],
    ['vendor', 'dashboard'],
  ]);
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);

  const query = useQuery({
    queryKey: ['vendor', 'offers', page],
    queryFn: ({ signal }) => fetchMyOffers(api, page, signal),
    placeholderData: keepPreviousData,
  });
  // OfferListItem has no product name; resolve it from my own products (first page).
  const products = useQuery({
    queryKey: ['vendor', 'products', { state: '', page: 1 }],
    queryFn: ({ signal }) => fetchMyProducts(api, { state: '', page: 1 }, signal),
  });
  const productName = (id: string) =>
    products.data?.items.find((item) => item.id === id)?.name ?? id;

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.offers.title" introKey="vendor.offers.intro" />
      <ActionFeedback action={action} />
      <QueryState
        query={query}
        resourceKey="vendor.offers.resource"
        isEmpty={(data) => data.items.length === 0}
      >
        {(data) => (
          <>
            <ul className="flex flex-col gap-3">
              {data.items.map((offer) => (
                <li
                  key={offer.id}
                  className="flex flex-col gap-2 rounded-md border border-border bg-surface p-4"
                >
                  <div className="flex flex-wrap items-center gap-2 text-sm">
                    <Link
                      to={`/products/${offer.productId}`}
                      className="font-semibold text-primary underline"
                    >
                      {productName(offer.productId)}
                    </Link>
                    <span>
                      {offer.kind === 'percent'
                        ? `${offer.value}%`
                        : `${offer.value} (${t('vendor.offers.kindFixed')})`}
                    </span>
                    <span className="text-muted">
                      {formatDate(offer.startsAtUtc, i18n.language)} →{' '}
                      {formatDate(offer.endsAtUtc, i18n.language)}
                    </span>
                    {offer.isCancelled ? (
                      <Badge tone="danger">{t('vendor.offers.cancelled')}</Badge>
                    ) : (
                      <StatusBadge status={offer.approvalState} />
                    )}
                  </div>
                  <RejectionReason reason={offer.rejectionReason} />
                  {!offer.isCancelled ? <EditOfferForm offer={offer} action={action} /> : null}
                </li>
              ))}
            </ul>
            <Pager page={data} onGo={(next) => setParams(next > 1 ? { page: String(next) } : {})} />
          </>
        )}
      </QueryState>
      <CreateOfferForm
        action={action}
        products={(products.data?.items ?? []).map((item) => ({
          value: item.id,
          label: item.name,
        }))}
      />
    </section>
  );
}

function OfferFields({
  kind,
  setKind,
  value,
  setValue,
  startsAt,
  setStartsAt,
  endsAt,
  setEndsAt,
}: {
  kind: string;
  setKind: (value: string) => void;
  value: string;
  setValue: (value: string) => void;
  startsAt: string;
  setStartsAt: (value: string) => void;
  endsAt: string;
  setEndsAt: (value: string) => void;
}) {
  const { t } = useTranslation();
  return (
    <>
      <SelectField
        label={t('vendor.common.kind')}
        value={kind}
        options={[
          { value: 'percent', label: t('vendor.offers.kindPercent') },
          { value: 'fixed', label: t('vendor.offers.kindFixed') },
        ]}
        onChange={setKind}
      />
      <TextField
        label={t('vendor.offers.value')}
        value={value}
        type="number"
        step="any"
        min="0"
        dir="ltr"
        required
        hint={t('vendor.offers.valueHint')}
        onChange={setValue}
      />
      <TextField
        label={t('vendor.offers.startsAt')}
        value={startsAt}
        type="datetime-local"
        dir="ltr"
        required
        onChange={setStartsAt}
      />
      <TextField
        label={t('vendor.offers.endsAt')}
        value={endsAt}
        type="datetime-local"
        dir="ltr"
        required
        onChange={setEndsAt}
      />
    </>
  );
}

function offerBody(kind: string, value: string, startsAt: string, endsAt: string) {
  const amount = parseNumber(value);
  const starts = toUtcIso(startsAt);
  const ends = toUtcIso(endsAt);
  if (amount === null || amount <= 0 || !starts || !ends || ends <= starts) return null;
  if (kind === 'percent' && (amount < 1 || amount > 99)) return null;
  return { kind, value: amount, startsAtUtc: starts, endsAtUtc: ends };
}

function EditOfferForm({ offer, action }: { offer: OfferItem; action: ActionState }) {
  const { t } = useTranslation();
  const api = useApi();
  const [kind, setKind] = useState(offer.kind);
  const [value, setValue] = useState(String(offer.value));
  const [startsAt, setStartsAt] = useState(toLocalInput(offer.startsAtUtc));
  const [endsAt, setEndsAt] = useState(toLocalInput(offer.endsAtUtc));
  const body = offerBody(kind, value, startsAt, endsAt);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!body) return;
    await action.run(() =>
      api.put(`/merchant/offers/${offer.id}`, { body: { productId: offer.productId, ...body } }),
    );
  }

  return (
    <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
      <OfferFields
        kind={kind}
        setKind={setKind}
        value={value}
        setValue={setValue}
        startsAt={startsAt}
        setStartsAt={setStartsAt}
        endsAt={endsAt}
        setEndsAt={setEndsAt}
      />
      <Button type="submit" variant="secondary" pending={action.pending} disabled={!body}>
        {t('vendor.offers.editTitle')}
      </Button>
      <ConfirmAction
        label={t('vendor.offers.cancelOffer')}
        title={t('vendor.offers.cancelTitle')}
        description={t('vendor.offers.cancelHint')}
        danger
        pending={action.pending}
        onConfirm={() => action.run(() => api.delete(`/merchant/offers/${offer.id}`))}
      />
    </form>
  );
}

function CreateOfferForm({
  action,
  products,
}: {
  action: ActionState;
  products: { value: string; label: string }[];
}) {
  const { t } = useTranslation();
  const api = useApi();
  const [productId, setProductId] = useState('');
  const [kind, setKind] = useState('percent');
  const [value, setValue] = useState('');
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const chosenProduct = productId || products[0]?.value || '';
  const body = offerBody(kind, value, startsAt, endsAt);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!body || !chosenProduct) return;
    const ok = await action.run(() =>
      api.post('/merchant/offers', {
        body: { productId: chosenProduct, ...body },
        schema: createdIdSchema,
      }),
    );
    if (ok) setValue('');
  }

  return (
    <Card title={t('vendor.offers.createTitle')}>
      {products.length === 0 ? (
        <p className="text-sm text-muted">{t('vendor.offers.noProducts')}</p>
      ) : (
        <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
          <SelectField
            label={t('vendor.offers.product')}
            value={chosenProduct}
            options={products}
            onChange={setProductId}
          />
          <OfferFields
            kind={kind}
            setKind={setKind}
            value={value}
            setValue={setValue}
            startsAt={startsAt}
            setStartsAt={setStartsAt}
            endsAt={endsAt}
            setEndsAt={setEndsAt}
          />
          <Button type="submit" pending={action.pending} disabled={!body}>
            {t('vendor.common.create')}
          </Button>
        </form>
      )}
    </Card>
  );
}
