import { Badge, Button, Checkbox } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { z } from 'zod';
import { useApi } from '../../app/api-context';
import { PERMISSIONS, allPermissions } from '../shared/admin-api';
import {
  ActionFeedback,
  AdminScreen,
  Card,
  ConfirmAction,
  PageTitle,
  QueryState,
  SelectField,
  StatusBadge,
  TextField,
  useAction,
  type ActionState,
} from '../shared/ui';
import { fetchStaff, type StaffItem } from './people-api';

const createdStaffSchema = z.object({ userId: z.string() });

export function StaffScreen() {
  return (
    <AdminScreen permission={PERMISSIONS.staff} resourceKey="admin.staff.resource">
      <Staff />
    </AdminScreen>
  );
}

function PermissionPicker({
  value,
  onChange,
}: {
  value: string[];
  onChange: (value: string[]) => void;
}) {
  const { t } = useTranslation();
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="text-sm font-semibold">{t('admin.staff.permissions')}</legend>
      <div className="flex flex-wrap gap-4">
        {allPermissions.map((permission) => (
          <label key={permission} className="flex items-center gap-2 text-sm">
            <Checkbox
              checked={value.includes(permission)}
              onCheckedChange={(checked) =>
                onChange(
                  checked === true
                    ? [...value, permission]
                    : value.filter((item) => item !== permission),
                )
              }
            />
            <span dir="ltr" className="font-mono text-xs">
              {permission}
            </span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}

function Staff() {
  const { t } = useTranslation();
  const api = useApi();
  const action = useAction([['admin', 'staff']]);
  const query = useQuery({
    queryKey: ['admin', 'staff'],
    queryFn: ({ signal }) => fetchStaff(api, signal),
  });
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [password, setPassword] = useState('');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [preferredLanguage, setPreferredLanguage] = useState('ar');
  const [permissions, setPermissions] = useState<string[]>([]);

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="admin.staff.title" introKey="admin.staff.intro" />
      <ActionFeedback action={action} />
      <Card title={t('admin.staff.create')}>
        <form
          className="flex flex-col gap-3"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            void (async () => {
              const ok = await action.run(() =>
                api.post('/admin/staff', {
                  body: {
                    email: email.trim(),
                    phone: phone.trim(),
                    password,
                    firstName: firstName.trim(),
                    lastName: lastName.trim(),
                    preferredLanguage,
                    permissions,
                  },
                  schema: createdStaffSchema,
                }),
              );
              if (ok) {
                setEmail('');
                setPhone('');
                setPassword('');
                setFirstName('');
                setLastName('');
                setPermissions([]);
              }
            })();
          }}
        >
          <div className="flex flex-wrap gap-3">
            <TextField
              label={t('admin.staff.firstName')}
              value={firstName}
              onChange={setFirstName}
              required
            />
            <TextField
              label={t('admin.staff.lastName')}
              value={lastName}
              onChange={setLastName}
              required
            />
            <TextField
              label={t('admin.common.email')}
              value={email}
              onChange={setEmail}
              required
              type="email"
              dir="ltr"
            />
            <TextField
              label={t('admin.common.phone')}
              value={phone}
              onChange={setPhone}
              required
              dir="ltr"
            />
            <TextField
              label={t('admin.staff.credentialLabel')}
              value={password}
              onChange={setPassword}
              required
              type="password"
              dir="ltr"
              hint={t('admin.staff.credentialHint')}
            />
            <SelectField
              label={t('admin.users.preferredLanguage')}
              value={preferredLanguage}
              options={['ar', 'en', 'ru'].map((code) => ({
                value: code,
                label: t(`language.${code}`),
              }))}
              onChange={setPreferredLanguage}
            />
          </div>
          <PermissionPicker value={permissions} onChange={setPermissions} />
          <div>
            <Button type="submit" disabled={action.pending}>
              {t('admin.common.create')}
            </Button>
          </div>
        </form>
      </Card>

      <QueryState
        query={query}
        resourceKey="admin.staff.resource"
        permission={PERMISSIONS.staff}
        isEmpty={(items) => items.length === 0}
      >
        {(items) => (
          <div className="flex flex-col gap-3">
            {items.map((member) => (
              <StaffRow key={member.id} member={member} />
            ))}
          </div>
        )}
      </QueryState>
    </section>
  );
}

function StaffRow({ member }: { member: StaffItem }) {
  const { t } = useTranslation();
  const api = useApi();
  const action: ActionState = useAction([['admin', 'staff']]);
  const [permissions, setPermissions] = useState<string[]>(member.permissions);
  const terminated = member.status === 'Suspended';

  return (
    <Card title={member.name}>
      <ActionFeedback action={action} />
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <span dir="ltr">{member.email}</span>
        <StatusBadge status={member.status} />
        {member.permissions.map((permission) => (
          <Badge key={permission} tone="neutral">
            <span dir="ltr" className="font-mono text-xs">
              {permission}
            </span>
          </Badge>
        ))}
      </div>
      <PermissionPicker value={permissions} onChange={setPermissions} />
      <div className="flex flex-wrap gap-2">
        <Button
          variant="secondary"
          disabled={action.pending}
          onClick={() =>
            void action.run(() =>
              api.put(`/admin/staff/${member.id}/permissions`, { body: { permissions } }),
            )
          }
        >
          {t('admin.staff.savePermissions')}
        </Button>
        {terminated ? (
          <ConfirmAction
            label={t('admin.staff.reactivate')}
            title={t('admin.staff.reactivateTitle')}
            pending={action.pending}
            onConfirm={() => action.run(() => api.post(`/admin/staff/${member.id}/reactivate`))}
          />
        ) : (
          <ConfirmAction
            label={t('admin.staff.terminate')}
            title={t('admin.staff.terminateTitle')}
            description={t('admin.staff.terminateHint')}
            reason="optional"
            danger
            pending={action.pending}
            onConfirm={(reason) =>
              action.run(() =>
                api.post(`/admin/staff/${member.id}/terminate`, {
                  body: { reason: reason || null },
                }),
              )
            }
          />
        )}
      </div>
    </Card>
  );
}
