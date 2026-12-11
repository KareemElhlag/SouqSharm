import { Button } from '@souqsharm/ui';
import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useApi } from '../../app/api-context';
import { formatDate } from '../shared/vendor-api';
import {
  ActionFeedback,
  Card,
  ConfirmAction,
  FileField,
  PageTitle,
  QueryState,
  SelectField,
  VendorScreen,
  useAction,
} from '../shared/ui';
import { UPLOAD_PURPOSES, fetchMyFiles, uploadFile, type UploadPurpose } from './files-api';

export function FilesScreen() {
  return (
    <VendorScreen resourceKey="vendor.files.resource">
      <Files />
    </VendorScreen>
  );
}

function Files() {
  const { t, i18n } = useTranslation();
  const api = useApi();
  const action = useAction([['vendor', 'files']]);
  const [file, setFile] = useState<File | null>(null);
  const [purpose, setPurpose] = useState<UploadPurpose>('store-media');
  const query = useQuery({
    queryKey: ['vendor', 'files'],
    queryFn: ({ signal }) => fetchMyFiles(api, signal),
  });

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!file) return;
    const ok = await action.run(() => uploadFile(api, file, purpose));
    if (ok) setFile(null);
  }

  return (
    <section className="flex flex-col gap-4">
      <PageTitle titleKey="vendor.files.title" introKey="vendor.files.intro" />
      <ActionFeedback action={action} />
      <Card title={t('vendor.files.uploadTitle')}>
        <form onSubmit={(event) => void submit(event)} className="flex flex-wrap items-end gap-3">
          <FileField
            label={t('vendor.common.upload')}
            accept="image/jpeg,image/png,image/webp"
            hint={t('vendor.common.uploadHint')}
            onChange={setFile}
          />
          <SelectField
            label={t('vendor.files.purpose')}
            value={purpose}
            options={UPLOAD_PURPOSES.map((value) => ({
              value,
              label: t(
                value === 'store-media'
                  ? 'vendor.files.purposeStore'
                  : 'vendor.files.purposeProduct',
              ),
            }))}
            onChange={(value) => setPurpose(value as UploadPurpose)}
          />
          <Button type="submit" pending={action.pending} disabled={!file}>
            {t('vendor.files.upload')}
          </Button>
        </form>
      </Card>
      <QueryState
        query={query}
        resourceKey="vendor.files.resource"
        isEmpty={(data) => data.length === 0}
      >
        {(data) => (
          <div className="overflow-x-auto rounded-md border border-border">
            <table className="w-full text-start text-sm">
              <thead className="bg-surface-muted">
                <tr>
                  {(['name', 'purpose', 'size', 'created'] as const).map((column) => (
                    <th key={column} scope="col" className="px-3 py-2 text-start font-semibold">
                      {t(`vendor.files.columns.${column}`)}
                    </th>
                  ))}
                  <th scope="col" className="px-3 py-2 text-start font-semibold">
                    {t('vendor.common.delete')}
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.map((item) => (
                  <tr key={item.id} className="border-t border-border">
                    <td className="px-3 py-2">
                      <span className="flex items-center gap-2">
                        <img src={item.url} alt="" className="h-10 w-10 rounded-md object-cover" />
                        {item.fileName}
                      </span>
                    </td>
                    <td className="px-3 py-2">{item.purpose}</td>
                    <td className="px-3 py-2">
                      {t('vendor.files.bytes', { size: item.sizeInBytes })}
                    </td>
                    <td className="px-3 py-2">{formatDate(item.createdAtUtc, i18n.language)}</td>
                    <td className="px-3 py-2">
                      <ConfirmAction
                        label={t('vendor.common.delete')}
                        title={t('vendor.files.deleteTitle')}
                        description={t('vendor.files.deleteHint')}
                        danger
                        pending={action.pending}
                        onConfirm={() => action.run(() => api.delete(`/files/${item.id}`))}
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </QueryState>
    </section>
  );
}
