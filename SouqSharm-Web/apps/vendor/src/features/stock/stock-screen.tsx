import { Alert, Button } from '@souqsharm/ui';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import { parseInteger } from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  FileField,
  PageTitle,
  SelectField,
  TextField,
  VendorScreen,
  useAction,
} from '../shared/ui';
import { stockResultSchema, type StockResult } from '../products/products-api';

export function StockScreen() {
  return (
    <VendorScreen resourceKey="vendor.stock.resource">
      <Stock />
    </VendorScreen>
  );
}

function Stock() {
  const { t } = useTranslation();
  const api = useApi();
  const action = useAction([
    ['vendor', 'products'],
    ['vendor', 'product'],
    ['vendor', 'dashboard'],
  ]);
  const [result, setResult] = useState<StockResult | null>(null);
  const [sku, setSku] = useState('');
  const [mode, setMode] = useState('set');
  const [quantity, setQuantity] = useState('');
  const [reference, setReference] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const quantityValue = parseInteger(quantity);
  const manualValid =
    Boolean(sku.trim()) && quantityValue !== null && (mode === 'add' || quantityValue >= 0);

  async function submitManual(event: FormEvent) {
    event.preventDefault();
    if (!manualValid) return;
    await action.run(async () => {
      const applied = await api.put('/merchant/stock', {
        body: {
          reference: reference.trim() || null,
          lines: [
            { productId: null, variantId: null, sku: sku.trim(), mode, quantity: quantityValue },
          ],
        },
        schema: stockResultSchema,
      });
      setResult(applied);
    });
  }

  async function submitImport(event: FormEvent) {
    event.preventDefault();
    if (!file) return;
    const ok = await action.run(async () => {
      const form = new FormData();
      form.set('file', file);
      const applied = await api.post('/merchant/stock/import', {
        body: form,
        schema: stockResultSchema,
      });
      setResult(applied);
    });
    if (ok) setFile(null);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.stock.title" introKey="vendor.stock.intro" />
      <ActionFeedback action={action} />
      {result ? (
        <Alert tone="success" role="status">
          {t('vendor.stock.result', { lines: result.lines, products: result.productsChanged })}
        </Alert>
      ) : null}
      <Card title={t('vendor.stock.manualTitle')}>
        <form
          onSubmit={(event) => void submitManual(event)}
          className="flex flex-wrap items-end gap-3"
        >
          <TextField
            label={t('vendor.common.sku')}
            value={sku}
            dir="ltr"
            required
            onChange={setSku}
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
          <TextField
            label={t('vendor.stock.reference')}
            value={reference}
            onChange={setReference}
          />
          <Button type="submit" pending={action.pending} disabled={!manualValid}>
            {t('vendor.stock.apply')}
          </Button>
        </form>
      </Card>
      <Card title={t('vendor.stock.importTitle')}>
        <p className="text-sm text-muted">{t('vendor.stock.importHint')}</p>
        <form
          onSubmit={(event) => void submitImport(event)}
          className="flex flex-wrap items-end gap-3"
        >
          <FileField
            label={t('vendor.stock.importFile')}
            accept=".csv,text/csv"
            onChange={setFile}
          />
          <Button type="submit" pending={action.pending} disabled={!file}>
            {t('vendor.stock.import')}
          </Button>
        </form>
      </Card>
    </section>
  );
}
