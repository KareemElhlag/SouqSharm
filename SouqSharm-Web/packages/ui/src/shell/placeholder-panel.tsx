import { useTranslation } from 'react-i18next';

/** What a P0 skeleton app shows in its content region: an honest "next phase" note, never invented rows. */
export function PlaceholderPanel() {
  const { t } = useTranslation();
  return (
    <section
      aria-labelledby="placeholder-title"
      className="max-w-2xl rounded-lg border border-border bg-surface p-6"
    >
      <h1 id="placeholder-title" className="text-lg font-semibold">
        {t('shell.placeholder.title')}
      </h1>
      <p className="mt-2 text-sm text-muted">{t('shell.placeholder.body')}</p>
    </section>
  );
}
