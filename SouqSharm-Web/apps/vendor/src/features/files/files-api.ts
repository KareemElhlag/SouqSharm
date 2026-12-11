import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';

/** UploadedFile: the key is what store/product media endpoints claim. */
export const uploadedFileSchema = z.object({
  id: z.string(),
  key: z.string(),
  purpose: z.string(),
  fileName: z.string(),
  contentType: z.string(),
  sizeInBytes: z.number().int(),
  url: z.string(),
  createdAtUtc: z.string(),
});
export type UploadedFile = z.infer<typeof uploadedFileSchema>;

export const UPLOAD_PURPOSES = ['store-media', 'product-media'] as const;
export type UploadPurpose = (typeof UPLOAD_PURPOSES)[number];

/** POST /api/files (multipart). Images only, checked from the bytes by the API. */
export function uploadFile(transport: Transport, file: File, purpose: UploadPurpose) {
  const form = new FormData();
  form.set('file', file);
  form.set('purpose', purpose);
  return transport.post('/files', { body: form, schema: uploadedFileSchema });
}

export function fetchMyFiles(transport: Transport, signal?: AbortSignal) {
  return transport.get('/files/mine', {
    schema: z.array(uploadedFileSchema),
    ...(signal ? { signal } : {}),
  });
}
