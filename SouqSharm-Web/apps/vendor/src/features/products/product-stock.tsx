import { Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { formatDate, pageFromParams, parseInteger } from '../shared/vendor-api';
import { Card, Pager, QueryState, SelectField, TextField, type ActionState } from '../shared/ui';
import { fetchStockMovements, type ProductDetails } from './products-api';

export function StockSection({
  product,
  action,
}: {
  product: ProductDetails;
  action: ActionState;
}) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const page = pageFromParams(params);
  const [target, setTarget] = useState('');
  const [mode, setMode] = useState('set');
  const [quantity, setQuantity] = useState('');
  const quantityValue = parseInteger(quantity);
  const valid = quantityValue !== null && (mode === 'add' || quantityValue >= 0);

  const movements = useQuery({
    queryKey: ['vendor', 'product', product.id, 'stock-movements', page],
    queryFn: ({ signal }) => fetchStockMovements(api, product.id, page, signal),
    placeholderData: keepPreviousData,
  });

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!valid) return;
    const ok = await action.run(() =>
      api.put('/merchant/stock', {
        body: {
          reference: null,
          lines: [
            {
              productId: product.id,
              variantId: target || null,
              sku: null,
              mode,
              quantity: quantityValue,
            },
          ],
        },
      }),
    );
    if (ok) setQuantity('');
  }

  return (
    <Card title={t('vendor.products.stockTitle')}>
      <p className="text-sm text-muted">{t('vendor.products.stockHint')}</p>
      <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
        <SelectField
          label={t('vendor.products.stockTarget')}
          value={target}
          options={[
            { value: '', label: t('vendor.products.baseProduct') },
            ...product.variants.map((variant) => ({
              value: variant.id,
              label: [variant.color, variant.size].filter(Boolean).join(' / ') || variant.id,
            })),
          ]}
          onChange={setTarget}
        />
        <SelectField
          label={t('vendor.products.stockMode')}
          value={mode}
          options={[
            { value: 'set', label: t('vendor.products.modeSet') },
            { value: 'add', label: t('vendor.products.modeAdd') },
          ]}
          onChange={setMode}
        />
        <TextField
          label={t('vendor.common.quantity')}
          value={quantity}
          type="number"
          dir="ltr"
          required
          onChange={setQuantity}
        />
        <Button type="submit" pending={action.pending} disabled={!valid}>
          {t('vendor.products.applyStock')}
        </Button>
      </form>
      <h3 className="text-sm font-bold">{t('vendor.products.movementsTitle')}</h3>
      <QueryState
        query={movements}
        resourceKey="vendor.products.movementsResource"
        isEmpty={(data) => data.items.length === 0}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['delta', 'quantityAfter', 'source', 'reference', 'at'] as const).map(
                      (column) => (
                        <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                          {t(`vendor.products.columnsMovements.${column}`)}
                        </th>
                      ),
                    )}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((movement, index) => (
                    <tr key={`${movement.atUtc}-${index}`} className="border-t border-border">
                      <td className="px-3 py-2">{movement.delta}</td>
                      <td className="px-3 py-2">{movement.quantityAfter}</td>
                      <td className="px-3 py-2">{movement.source}</td>
                      <td className="px-3 py-2">{movement.reference ?? t('vendor.common.none')}</td>
                      <td className="px-3 py-2">{formatDate(movement.atUtc, i18n.language)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={data} onGo={(next) => setParams(next > 1 ? { page: String(next) } : {})} />
          </>
        )}
      </QueryState>
    </Card>
  );
}
