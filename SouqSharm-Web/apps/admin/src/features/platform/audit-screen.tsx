import { Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate, pageFromParams } from '../shared/admin-api';
import { AdminScreen, PageTitle, Pager, QueryState, TextField } from '../shared/ui';
import { fetchAudit } from './platform-api';

export function AuditScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.audit} resourceKey="admin.audit.resource">
      <Audit />
    </AdminScreen>
  );
}

function Audit() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const actionFilter = params.get('action') ?? '';
  const entityType = params.get('entityType') ?? '';
  const page = pageFromParams(params);
  const [draftAction, setDraftAction] = useState(actionFilter);
  const [draftEntity, setDraftEntity] = useState(entityType);

  const query = useQuery({
    queryKey: ['admin', 'audit', { action: actionFilter, entityType, page }],
    queryFn: ({ signal }) => fetchAudit(api, { action: actionFilter, entityType, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { action?: string; entityType?: string; page?: number }) {
    const merged = { action: actionFilter, entityType, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.action) out.set('action', merged.action);
    if (merged.entityType) out.set('entityType', merged.entityType);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.audit.title" introKey="admin.audit.intro" />
      <form
        role="search"
        className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          apply({ action: draftAction.trim(), entityType: draftEntity.trim() });
        }}
      >
        <TextField
          label={t('admin.audit.actionFilter')}
          value={draftAction}
          onChange={setDraftAction}
          dir="ltr"
          hint={t('admin.audit.actionHint')}
        />
        <TextField
          label={t('admin.audit.entityType')}
          value={draftEntity}
          onChange={setDraftEntity}
          dir="ltr"
        />
        <Button type="submit">{t('admin.common.apply')}</Button>
      </form>
      <QueryState
        query={query}
        resourceKey="admin.audit.resource"
        permission={PERMISSIONS.audit}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(actionFilter || entityType)}
        onClearFilters={() => {
          setDraftAction('');
          setDraftEntity('');
          setParams({});
        }}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['time', 'actor', 'action', 'entity', 'details'] as const).map((column) => (
                      <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                        {t(`admin.audit.columns.${column}`)}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((entry) => (
                    <tr key={entry.id} className="border-t border-border align-top">
                      <td className="px-3 py-2">
                        {formatDate(entry.occurredAtUtc, i18n.language)}
                      </td>
                      <td className="px-3 py-2">
                        {entry.actorType}
                        {entry.actorUserId ? (
                          <div className="font-mono text-xs text-muted" dir="ltr">
                            {entry.actorUserId}
                          </div>
                        ) : null}
                      </td>
                      <td className="px-3 py-2 font-mono text-xs" dir="ltr">
                        {entry.action}
                      </td>
                      <td className="px-3 py-2">
                        {entry.entityType ?? '—'}
                        {entry.entityId ? (
                          <div className="font-mono text-xs text-muted" dir="ltr">
                            {entry.entityId}
                          </div>
                        ) : null}
                      </td>
                      <td className="max-w-72 px-3 py-2">
                        {entry.details ? (
                          <code className="break-all text-xs" dir="ltr">
                            {JSON.stringify(entry.details)}
                          </code>
                        ) : (
                          '—'
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={data} onGo={(next) => apply({ page: next })} />
          </>
        )}
      </QueryState>
    </section>
  );
}
