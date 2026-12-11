import { Badge, Button } from '@souqsharm/ui';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate, pageFromParams } from '../shared/admin-api';
import {
  AdminScreen,
  PageTitle,
  Pager,
  QueryState,
  SelectField,
  StatusBadge,
  TextField,
} from '../shared/ui';
import { fetchUsers } from './people-api';

export function UsersScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.users} resourceKey="admin.users.resource">
      <Users />
    </AdminScreen>
  );
}

function Users() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const [params, setParams] = useSearchParams();
  const type = params.get('type') ?? '';
  const status = params.get('status') ?? '';
  const search = params.get('search') ?? '';
  const page = pageFromParams(params);
  const [draftSearch, setDraftSearch] = useState(search);

  const query = useQuery({
    queryKey: ['admin', 'users', { type, status, search, page }],
    queryFn: ({ signal }) => fetchUsers(api, { type, status, search, page }, signal),
    placeholderData: keepPreviousData,
  });

  function apply(next: { type?: string; status?: string; search?: string; page?: number }) {
    const merged = { type, status, search, page: 1, ...next };
    const out = new URLSearchParams();
    if (merged.type) out.set('type', merged.type);
    if (merged.status) out.set('status', merged.status);
    if (merged.search) out.set('search', merged.search);
    if (merged.page > 1) out.set('page', String(merged.page));
    setParams(out);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.users.title" introKey="admin.users.intro" />
      <form
        role="search"
        className="flex flex-wrap items-end gap-3 rounded-md border border-border bg-surface p-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          apply({ search: draftSearch.trim() });
        }}
      >
        <SelectField
          label={t('admin.users.accountType')}
          value={type}
          options={[
            { value: '', label: t('admin.common.all') },
            { value: 'individual', label: t('admin.users.individual') },
            { value: 'merchant', label: t('admin.users.merchant') },
          ]}
          onChange={(value) => apply({ type: value })}
        />
        <SelectField
          label={t('admin.common.status')}
          value={status}
          options={['', 'Active', 'Suspended', 'Closed'].map((value) => ({
            value,
            label: value === '' ? t('admin.common.all') : t(`admin.status.${value}`),
          }))}
          onChange={(value) => apply({ status: value })}
        />
        <TextField label={t('admin.common.search')} value={draftSearch} onChange={setDraftSearch} />
        <Button type="submit">{t('admin.common.apply')}</Button>
      </form>
      <QueryState
        query={query}
        resourceKey="admin.users.resource"
        permission={PERMISSIONS.users}
        isEmpty={(data) => data.items.length === 0}
        hasActiveFilters={Boolean(type || status || search)}
        onClearFilters={() => {
          setDraftSearch('');
          setParams({});
        }}
      >
        {(data) => (
          <>
            <div className="overflow-x-auto rounded-md border border-border">
              <table className="w-full text-start text-sm">
                <thead className="bg-surface-muted">
                  <tr>
                    {(['name', 'type', 'contact', 'status', 'created'] as const).map((column) => (
                      <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                        {t(`admin.users.columns.${column}`)}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((user) => (
                    <tr key={user.id} className="border-t border-border">
                      <td className="px-3 py-2">
                        <Link
                          to={`/users/${user.id}`}
                          className="font-semibold text-primary underline"
                        >
                          {user.displayName}
                        </Link>
                      </td>
                      <td className="px-3 py-2">
                        <Badge tone="neutral">
                          {user.accountType === 'merchant'
                            ? t('admin.users.merchant')
                            : user.accountType === 'individual'
                              ? t('admin.users.individual')
                              : user.accountType}
                        </Badge>
                      </td>
                      <td className="px-3 py-2" dir="ltr">
                        {user.email ?? user.phone ?? '—'}
                      </td>
                      <td className="px-3 py-2">
                        <StatusBadge status={user.status} />
                      </td>
                      <td className="px-3 py-2">{formatDate(user.createdAtUtc, i18n.language)}</td>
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
