import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { useTranslation } from 'react-i18next';
import {
  AccountBadge,
  AppShell,
  Badge,
  Button,
  DataState,
  Input,
  UiProvider,
  isLanguage,
  storageKey,
  type DataStateProps,
} from '../src';
import { ComponentsGallery } from './components-gallery';
import './styles.css';

/**
 * Development-only gallery: every DataState on the real shell, with labelled SAMPLE rows. It exists so the states can be
 * opened and photographed at 360/768/1280 in ar/en/ru. It is not part of any app.
 * Open: /preview/?state=loading&lang=ar  (states below). Sample data, not real stores.
 */
type Store = { number: string; name: string; status: 'Active' | 'Pending' };

const SAMPLE_ROWS: Store[] = [
  {
    number: '100000000123',
    name: 'Blue Beam Diving and Marine Activities Store, Naama Bay Sharm',
    status: 'Active',
  },
  {
    number: '100000000124',
    name: 'متجر الشعاع الأزرق للغوص والأنشطة البحرية في خليج نعمة شرم الشيخ',
    status: 'Pending',
  },
  { number: '100000000125', name: 'Sample store 3', status: 'Active' },
];

const params = new URLSearchParams(window.location.search);
const state = params.get('state') ?? 'ready';
const lang = params.get('lang');
const initialLanguage = isLanguage(lang) ? lang : 'ar';
// Same path as the real apps: the stored choice (ss_lang) decides the language after hydration.
window.localStorage.setItem(storageKey, initialLanguage);

const base: Pick<DataStateProps<Store[]>, 'resource'> = {
  resource: initialLanguage === 'ar' ? 'المتاجر' : initialLanguage === 'ru' ? 'магазины' : 'stores',
};
const updatedAt = new Date('2026-12-11T09:30:00Z');

const PROPS: Record<string, Omit<DataStateProps<Store[]>, 'children' | 'resource'>> = {
  loading: { status: 'pending', data: undefined },
  ready: { status: 'success', data: SAMPLE_ROWS },
  empty: { status: 'success', data: [] },
  'no-results': {
    status: 'success',
    data: [],
    hasActiveFilters: true,
    onClearFilters: () => undefined,
  },
  denied: {
    status: 'error',
    data: undefined,
    error: { kind: 'forbidden', permission: 'stores.manage' },
  },
  offline: {
    status: 'error',
    data: undefined,
    error: { kind: 'offline' },
    onRetry: () => undefined,
  },
  'offline-stale': {
    status: 'error',
    data: SAMPLE_ROWS,
    error: { kind: 'offline' },
    onRetry: () => undefined,
    updatedAt,
  },
  error: {
    status: 'error',
    data: undefined,
    error: { kind: 'request', traceId: 'sample-trace-0001' },
    onRetry: () => undefined,
  },
  'error-stale': {
    status: 'error',
    data: SAMPLE_ROWS,
    error: { kind: 'request', traceId: 'sample-trace-0001' },
    onRetry: () => undefined,
    updatedAt,
  },
  refreshing: { status: 'success', data: SAMPLE_ROWS, isFetching: true },
};

function Gallery() {
  const { t } = useTranslation();
  const props = PROPS[state] ?? PROPS['ready'];
  if (!props) return null;
  return (
    <AppShell
      areaTitle={t('shell.area.admin')}
      account={<AccountBadge name="Sample account" onSignOut={() => undefined} />}
      navigation={
        <ul className="flex flex-col gap-1">
          {['Stores', 'Orders', 'Catalog'].map((label) => (
            <li key={label}>
              <a className="block rounded-md px-3 py-2 text-sm hover:bg-surface-muted" href="#main">
                {label}
              </a>
            </li>
          ))}
        </ul>
      }
    >
      <div className="mb-3 flex flex-wrap items-end gap-2">
        <Input aria-label="Search" placeholder="Search" className="max-w-xs" />
        <Button variant="accent">Sample action</Button>
        <Button variant="secondary">Filter</Button>
      </div>
      <DataState<Store[]> {...base} {...props}>
        {(rows) => (
          <ul className="flex flex-col divide-y divide-border rounded-lg border border-border bg-surface">
            {rows.map((row) => (
              <li key={row.number} className="flex flex-wrap items-center gap-3 px-4 py-3">
                <span dir="ltr" className="font-mono text-sm text-muted">
                  <bdi>{row.number}</bdi>
                </span>
                <span className="min-w-0 flex-1 text-sm font-medium">{row.name}</span>
                <Badge tone={row.status === 'Active' ? 'success' : 'warning'}>{row.status}</Badge>
              </li>
            ))}
          </ul>
        )}
      </DataState>
    </AppShell>
  );
}

const root = document.getElementById('root');
if (!root) throw new Error('preview/index.html has no #root element.');
createRoot(root).render(
  <StrictMode>
    <UiProvider initialLanguage={initialLanguage}>
      {params.get('view') === 'components' ? (
        <ComponentsGallery language={initialLanguage} />
      ) : (
        <Gallery />
      )}
    </UiProvider>
  </StrictMode>,
);
