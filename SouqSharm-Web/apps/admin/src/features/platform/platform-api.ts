import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, localizedSchema, pagedSchema } from '../shared/admin-api';

function settingValue<T extends z.ZodType>(value: T) {
  return z.object({
    value,
    source: z.string(),
    updatedAtUtc: z.string().nullable().optional(),
    updatedBy: z.string().nullable().optional(),
  });
}

/** GET /api/admin/settings. Booking templates are read-only here: bookings are deferred. */
export const platformSettingsSchema = z.object({
  whatsAppNumber: settingValue(z.string().nullable()),
  orderMessageTemplates: settingValue(localizedSchema),
  bookingMessageTemplates: settingValue(localizedSchema),
  languages: settingValue(z.array(z.string())),
  supportedLanguages: z.array(z.string()),
});
export type PlatformSettings = z.infer<typeof platformSettingsSchema>;

export const auditItemSchema = z.object({
  id: z.string(),
  occurredAtUtc: z.string(),
  actorUserId: z.string().nullable().optional(),
  actorType: z.string(),
  action: z.string(),
  entityType: z.string().nullable().optional(),
  entityId: z.string().nullable().optional(),
  details: z.unknown().nullable().optional(),
});
export type AuditItem = z.infer<typeof auditItemSchema>;

export function fetchSettings(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/settings', {
    schema: platformSettingsSchema,
    ...(signal ? { signal } : {}),
  });
}

export function fetchAudit(
  transport: Transport,
  filters: { action: string; entityType: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/admin/audit', {
    query: {
      action: filters.action || null,
      entityType: filters.entityType || null,
      page: filters.page,
      pageSize: PAGE_SIZE,
    },
    schema: pagedSchema(auditItemSchema),
    ...(signal ? { signal } : {}),
  });
}
