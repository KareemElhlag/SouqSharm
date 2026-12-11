import { Alert, Badge, Button, Checkbox } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import {
  PERMISSIONS,
  formatDate,
  translationsFrom,
  translationsPayload,
  type Translations,
} from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  Card,
  ConfirmAction,
  DetailRow,
  PageTitle,
  QueryState,
  TextField,
  TranslationsFields,
  useAction,
} from '../shared/ui';
import { fetchSettings, platformSettingsSchema, type PlatformSettings } from './platform-api';

export function SettingsScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.settings} resourceKey="admin.settings.resource">
      <Settings />
    </AdminScreen>
  );
}

function SourceNote({
  source,
  updatedAtUtc,
}: {
  source: string;
  updatedAtUtc?: string | null | undefined;
}) {
  const { t, i18n } = useTranslation();
  return (
    <span className="text-xs text-muted">
      {t('admin.settings.source')}: {source}
      {updatedAtUtc ? ` · ${formatDate(updatedAtUtc, i18n.language)}` : ''}
    </span>
  );
}

function Settings() {
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'settings'],
    queryFn: ({ signal }) => fetchSettings(api, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.settings.title" introKey="admin.settings.intro" />
      <QueryState
        query={query}
        resourceKey="admin.settings.resource"
        permission={PERMISSIONS.settings}
      >
        {(settings) => <SettingsBody settings={settings} />}
      </QueryState>
    </section>
  );
}

function SettingsBody({ settings }: { settings: PlatformSettings }) {
  const { t } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'settings']]);
  const [whatsAppNumber, setWhatsAppNumber] = useState(settings.whatsAppNumber.value ?? '');
  const [orderTemplates, setOrderTemplates] = useState<Translations>(() =>
    translationsFrom(settings.orderMessageTemplates.value),
  );
  const [languages, setLanguages] = useState<string[]>(settings.languages.value);
  useEffect(() => {
    setWhatsAppNumber(settings.whatsAppNumber.value ?? '');
    setOrderTemplates(translationsFrom(settings.orderMessageTemplates.value));
    setLanguages(settings.languages.value);
  }, [settings]);

  const update = (body: Record<string, unknown>) => () =>
    api.put('/admin/settings', { body, schema: platformSettingsSchema });

  return (
    <>
      <ActionFeedback action={action} />

      <Card title={t('admin.settings.whatsApp')}>
        <SourceNote
          source={settings.whatsAppNumber.source}
          updatedAtUtc={settings.whatsAppNumber.updatedAtUtc}
        />
        <form
          className="flex flex-wrap items-end gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void action.run(update({ whatsAppNumber: whatsAppNumber.trim() || null }));
          }}
        >
          <TextField
            label={t('admin.settings.whatsAppNumber')}
            value={whatsAppNumber}
            onChange={setWhatsAppNumber}
            dir="ltr"
            hint={t('admin.settings.whatsAppHint')}
          />
          <Button type="submit" disabled={action.pending}>
            {t('admin.common.save')}
          </Button>
          <ConfirmAction
            label={t('admin.settings.reset')}
            title={t('admin.settings.resetTitle')}
            description={t('admin.settings.resetHint')}
            pending={action.pending}
            onConfirm={() => action.run(update({ reset: ['whatsAppNumber'] }))}
          />
        </form>
      </Card>

      <Card title={t('admin.settings.orderTemplates')}>
        <SourceNote
          source={settings.orderMessageTemplates.source}
          updatedAtUtc={settings.orderMessageTemplates.updatedAtUtc}
        />
        <p className="text-sm text-muted">{t('admin.settings.orderTemplatesHint')}</p>
        <form
          className="flex flex-col gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void action.run(update({ orderMessageTemplates: translationsPayload(orderTemplates) }));
          }}
        >
          <TranslationsFields
            legend={t('admin.settings.orderTemplates')}
            names={orderTemplates}
            onNames={setOrderTemplates}
          />
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={action.pending}>
              {t('admin.common.save')}
            </Button>
            <ConfirmAction
              label={t('admin.settings.reset')}
              title={t('admin.settings.resetTitle')}
              description={t('admin.settings.resetHint')}
              pending={action.pending}
              onConfirm={() => action.run(update({ reset: ['orderMessageTemplates'] }))}
            />
          </div>
        </form>
      </Card>

      <Card title={t('admin.settings.languages')}>
        <SourceNote
          source={settings.languages.source}
          updatedAtUtc={settings.languages.updatedAtUtc}
        />
        <form
          className="flex flex-col gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void action.run(update({ languages }));
          }}
        >
          <div className="flex flex-wrap gap-4">
            {settings.supportedLanguages.map((code) => (
              <label key={code} className="flex items-center gap-2 text-sm font-semibold">
                <Checkbox
                  checked={languages.includes(code)}
                  onCheckedChange={(checked) =>
                    setLanguages(
                      checked === true
                        ? [...languages, code]
                        : languages.filter((item) => item !== code),
                    )
                  }
                />
                {t(`language.${code}`, { defaultValue: code })}
              </label>
            ))}
          </div>
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={action.pending || languages.length === 0}>
              {t('admin.common.save')}
            </Button>
            <ConfirmAction
              label={t('admin.settings.reset')}
              title={t('admin.settings.resetTitle')}
              description={t('admin.settings.resetHint')}
              pending={action.pending}
              onConfirm={() => action.run(update({ reset: ['languages'] }))}
            />
          </div>
        </form>
      </Card>

      <Card title={t('admin.settings.bookingTemplates')}>
        <Alert tone="info">{t('admin.settings.bookingTemplatesDeferred')}</Alert>
        <SourceNote
          source={settings.bookingMessageTemplates.source}
          updatedAtUtc={settings.bookingMessageTemplates.updatedAtUtc}
        />
        {Object.entries(settings.bookingMessageTemplates.value).map(([code, text]) => (
          <DetailRow key={code} label={t(`language.${code}`, { defaultValue: code })}>
            {text}
          </DetailRow>
        ))}
        <div>
          <Badge tone="neutral">{t('admin.common.deferred')}</Badge>
        </div>
      </Card>
    </>
  );
}
