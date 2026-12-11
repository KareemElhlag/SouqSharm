import { AreaGate } from '@souqsharm/auth';
import { PlaceholderPanel } from '@souqsharm/ui';
import { useTranslation } from 'react-i18next';

/** P0: the real shell and the real access check, with no data screen behind them yet. */
export function Home() {
  const { t } = useTranslation();
  return (
    <AreaGate accountType="merchant" resource={t('shell.area.vendor')}>
      <PlaceholderPanel />
    </AreaGate>
  );
}
