import { useTranslation } from 'react-i18next';
import { cn } from '../lib/cn';
import { languages } from '../i18n/languages';
import { useLanguage } from '../i18n/use-language';

/** Language names are written in their own language, so a reader who cannot read the current one can still find theirs. */
export function LanguageSwitch({ className }: { className?: string }) {
  const { t } = useTranslation();
  const { language, setLanguage } = useLanguage();

  return (
    <div
      role="group"
      aria-label={t('language.label')}
      className={cn('flex items-center gap-1', className)}
    >
      {languages.map((code) => (
        <button
          key={code}
          type="button"
          lang={code}
          aria-pressed={language === code}
          onClick={() => setLanguage(code)}
          className={cn(
            'min-h-control-touch min-w-control-touch rounded-md px-2 text-sm md:min-h-control md:min-w-control',
            language === code
              ? 'bg-primary text-primary-foreground'
              : 'text-foreground hover:bg-surface-muted',
          )}
        >
          {t(`language.${code}`)}
        </button>
      ))}
    </div>
  );
}
