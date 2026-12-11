import { Badge } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, formatDate } from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  Card,
  ConfirmAction,
  DetailRow,
  QueryState,
  StatusBadge,
  useAction,
} from '../shared/ui';
import { fetchUser, type UserDetails } from './people-api';

export function UserDetailScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.users} resourceKey="admin.users.resource">
      <UserDetail />
    </AdminScreen>
  );
}

function UserDetail() {
  const { id = '' } = useParams();
  const api = useApi();
  const query = useQuery({
    queryKey: ['admin', 'users', id],
    queryFn: ({ signal }) => fetchUser(api, id, signal),
  });
  return (
    <section className="flex flex-col gap-4">
      <QueryState query={query} resourceKey="admin.users.resource" permission={PERMISSIONS.users}>
        {(user) => <UserBody user={user} />}
      </QueryState>
    </section>
  );
}

function UserBody({ user }: { user: UserDetails }) {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'users']]);
  const base = `/admin/users/${user.id}`;

  return (
    <>
      <div>
        <Link to="/users" className="text-sm font-semibold text-primary underline">
          {t('admin.users.backToUsers')}
        </Link>
        <h1 className="text-xl font-extrabold">{user.displayName}</h1>
        <div className="flex flex-wrap gap-2">
          <StatusBadge status={user.status} />
          <Badge tone="neutral">
            {user.accountType === 'merchant'
              ? t('admin.users.merchant')
              : t('admin.users.individual')}
          </Badge>
          {user.isVerified ? <Badge tone="success">{t('admin.users.verified')}</Badge> : null}
        </div>
      </div>
      <ActionFeedback action={action} />

      <Card title={t('admin.users.details')}>
        <DetailRow label={t('admin.common.email')}>
          <span dir="ltr">{user.email ?? '—'}</span>
          {user.email ? (
            <>
              {' '}
              <Badge tone={user.emailConfirmed ? 'success' : 'warning'}>
                {user.emailConfirmed ? t('admin.users.confirmed') : t('admin.users.unconfirmed')}
              </Badge>
            </>
          ) : null}
        </DetailRow>
        <DetailRow label={t('admin.common.phone')}>
          <span dir="ltr">{user.phone ?? '—'}</span>
          {user.phone ? (
            <>
              {' '}
              <Badge tone={user.phoneConfirmed ? 'success' : 'warning'}>
                {user.phoneConfirmed ? t('admin.users.confirmed') : t('admin.users.unconfirmed')}
              </Badge>
            </>
          ) : null}
        </DetailRow>
        <DetailRow label={t('admin.users.preferredLanguage')}>
          {t(`language.${user.preferredLanguage}`, { defaultValue: user.preferredLanguage })}
        </DetailRow>
        <DetailRow label={t('admin.users.columns.created')}>
          {formatDate(user.createdAtUtc, i18n.language)}
        </DetailRow>
        <DetailRow label={t('admin.users.lastLogin')}>
          {user.lastLoginAtUtc
            ? formatDate(user.lastLoginAtUtc, i18n.language)
            : t('admin.common.none')}
        </DetailRow>
        {user.suspensionReason ? (
          <DetailRow label={t('admin.users.suspensionReason')}>
            {user.suspensionReason}
            {user.suspendedAtUtc ? ` (${formatDate(user.suspendedAtUtc, i18n.language)})` : ''}
          </DetailRow>
        ) : null}
        {user.store ? (
          <DetailRow label={t('admin.users.store')}>
            <Link
              to={`/stores/${user.store.storeId}`}
              className="font-mono text-primary underline"
              dir="ltr"
            >
              {user.store.storeNumber}
            </Link>{' '}
            <StatusBadge status={user.store.status} />
          </DetailRow>
        ) : null}
      </Card>

      {user.addresses && user.addresses.length > 0 ? (
        <Card title={t('admin.users.addresses')}>
          <ul className="flex flex-col gap-2 text-sm">
            {user.addresses.map((address) => (
              <li key={address.id}>
                <strong>{address.label}</strong>: {address.city}، {address.area}، {address.street}
                {address.building ? `، ${address.building}` : ''}
                {address.isDefault ? (
                  <>
                    {' '}
                    <Badge tone="info">{t('admin.users.defaultAddress')}</Badge>
                  </>
                ) : null}
              </li>
            ))}
          </ul>
        </Card>
      ) : null}

      <Card title={t('admin.users.actions')}>
        <div className="flex flex-wrap gap-2">
          {user.status === 'Active' ? (
            <ConfirmAction
              label={t('admin.users.suspend')}
              title={t('admin.users.suspendTitle')}
              reason="required"
              danger
              pending={action.pending}
              onConfirm={(reason) =>
                action.run(() => api.post(`${base}/suspend`, { body: { reason } }))
              }
            />
          ) : null}
          {user.status === 'Suspended' ? (
            <ConfirmAction
              label={t('admin.users.restore')}
              title={t('admin.users.restoreTitle')}
              pending={action.pending}
              onConfirm={() => action.run(() => api.post(`${base}/restore`))}
            />
          ) : null}
          {user.status !== 'Closed' ? (
            <ConfirmAction
              label={t('admin.users.close')}
              title={t('admin.users.closeTitle')}
              description={t('admin.users.closeHint')}
              reason="required"
              danger
              pending={action.pending}
              onConfirm={(reason) =>
                action.run(() => api.post(`${base}/close`, { body: { reason } }))
              }
            />
          ) : (
            <p className="text-sm text-muted">{t('admin.users.closedNote')}</p>
          )}
        </div>
      </Card>
    </>
  );
}
