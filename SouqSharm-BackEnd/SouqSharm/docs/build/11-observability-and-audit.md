# 11 — اللوجز والتتبع وسجل التدقيق (Observability + Audit)

> الطلب: `.kmg/requests/20261130-1631-observability-and-audit`. الإصدارات: Serilog.AspNetCore 11.0.0، Serilog.Sinks.Seq 9.2.0، OpenTelemetry 1.21.0.

## الأجزاء الأربعة
| الجزء | فين | بيروح فين |
|---|---|---|
| Structured logging | `Api.Shared/Observability/ObservabilityExtensions.AddObservability` (Serilog) | Console دايماً + Seq لو `Observability:Seq:Url` متحدد |
| Tracing + Metrics | نفس الملف (OpenTelemetry): ASP.NET Core، HttpClient، Npgsql، و `SouqTelemetry` | OTLP (`Observability:Otlp:TracesEndpoint` / `MetricsEndpoint`)، الـ Traces بتتعرض في Seq |
| Audit trail | `SharedKernel.Infrastructure/Auditing` → جدول `audit.audit_entries` | PostgreSQL (مش اللوجز) |
| Provider logs | `OutboxDispatcher`: Span `outbox.send` + Metrics `souqsharm.provider.calls` و `souqsharm.provider.duration` (tags: channel, provider, outcome) | Seq / OTLP |

## اللوجز
- كل سطر فيه `TraceId`/`SpanId` و `Application` و `Environment`، وبعد الـ Authentication فيه `UserId` (`UseUserLogContext`).
- سطر واحد لكل Request (`UseRequestLogging`): الـ 5xx والاستثناءات Error، و `/health` Verbose، والباقي Information. `Microsoft.*` من Warning وطالع.
- **الإخفاء (`SensitiveDataEnricher`):** أي Property اسمها زي سر (password, token, secret, hash, pepper, apikey, cookie, authorization, code/otp/pin/cvv …) بتبقى `***`، وبيانات التواصل (email, phone, identifier, recipient) بتتخبي جزئياً (`mo***@example.com`). ده شغال **جوه الكائنات كمان** (`{@Command}`)، والقواعد نفسها في `SharedKernel.Primitives.SensitiveData`.
- **متكتبش أسرار في نص الرسالة نفسه** (`"code {Code}"` ماشي، `$"code {code}"` لأ): الإخفاء بيشتغل على الـ Properties بس.
- مستويات إضافية من الإعدادات: قسم `Serilog` في appsettings (`ReadFrom.Configuration`).

## سجل التدقيق (Audit trail)
جدول واحد `audit.audit_entries`: `occurred_at_utc, action, entity_type, entity_id, details (jsonb), actor_user_id, is_authenticated, trace_id, ip_address, user_agent`.

| الطريقة | امتى | المعاملة |
|---|---|---|
| `[Audited]` على الـ Entity (`User` حالياً) | أي إنشاء/تعديل/حذف بيتسجل تلقائياً (`user.created/updated/deleted`) بالقيم القديمة والجديدة | **نفس الـ SaveChanges**: لو اتعمل Rollback السطر مبيتكتبش |
| `IAuditLog.RecordAsync(action, …)` | أحداث مش تعديل بيانات: الدخول، تغيير الباسورد، إنهاء الجلسات، إعادة استخدام Refresh token | بيتحفظ على طول في معاملة لوحده (محاولة دخول فاشلة لازم تفضل متسجلة) |

- أسماء أحداث Identity في `Auth/Common/AuditActions.cs` (`identity.login.succeeded|failed|locked_out|refused_locked`، `identity.password.changed|reset`، `identity.session.revoked|refresh_token_reused`).
- الأعمدة التقنية (`RowVersion`، `ModifiedAtUtc/By`) مبتتسجلش، وتعديل من غير تغيير حقيقي مبيعملش سطر.
- الجدول ملك `AuditDbContext` (schema `audit`)؛ باقي الـ DbContexts بتشوفه بـ `ExcludeFromMigrations`، فالـ Migration بتاعته بتطلع من `AuditDbContext` بس.
- البحث جوه `details` بيتعمل بمعاملات `jsonb` (مش `Contains` على النص).

### إزاي تضيف تدقيق لموديول جديد
1. حط `[Audited]` على الـ Entity اللي عايز تعديلاتها تتسجل، **أو**
2. احقن `IAuditLog` وسجّل الحدث بعد العملية: `await audit.RecordAsync("store.verification.approved", "Store", id.ToString(), new Dictionary<string, string?> { ["reason"] = reason }, cancellationToken: ct);`
3. سمّي الحدث `<module>.<thing>.<verb-past>` بحروف صغيرة.

## التشغيل محلياً (Seq)
```
docker compose up -d seq
```
- الواجهة: `http://localhost:8081`، والـ Ingestion: `http://localhost:5341` (مربوط على 127.0.0.1 بس، من غير Auth — للتطوير بس).
- `appsettings.Development.json` فيه `Seq:Url` و `Otlp:TracesEndpoint = http://localhost:5341/ingest/otlp/v1/traces`.
- Seq مبيستقبلش Metrics، فالـ `MetricsEndpoint` فاضي في Development (حطه لو عندك Collector).

## الإنتاج
- `Observability:Seq:ApiKey` و `Observability:Otlp:Headers` **أسرار**: من الـ Secret store/Environment variables، مش من الملفات.
- لو الـ Seq أو الـ Collector وقع: التصدير Async و Batched، الـ Requests مبتفشلش.

## القادم
- تنظيف `audit_entries` القديمة (Retention) مع تنظيف H4.
- Migration لـ `AuditDbContext` ضمن C1.
