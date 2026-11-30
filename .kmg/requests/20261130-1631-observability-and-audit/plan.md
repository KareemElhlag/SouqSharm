<!-- CREATE-FEATURE PLAN: observability and audit. -->
# Plan: اللوجز والمراقبة وسجل العمليات (Seq)

## Goal and scope
1) **Structured logging** بـ Serilog لكل الـ API: كل سطر فيه `traceId` و `userId` (لو داخل) والمسار والبيئة، مع **إخفاء البيانات الحساسة** (باسورد، توكن، كود، إيميل/موبايل بيتخفوا جزئياً)، وتخزين في **Seq** (في docker-compose جنب PostgreSQL).
2) **Tracing + metrics** بـ OpenTelemetry (ASP.NET Core، HttpClient، Npgsql/EF Core) ويتبعتوا OTLP لـ Seq (اللوجز والـ traces مع بعض)، والـ metrics جاهزة لأي backend (OTLP) بعدين.
3) **Audit trail**: جدول append-only فيه مين عمل إيه وإمتى ومنين (قبل/بعد للتغييرات)، لأحداث الأمان (دخول ناجح/فاشل، قفل، تغيير/إعادة باسورد، إنهاء جلسات) وتغييرات الكيانات المعلّمة.
4) **Provider logs**: كل نداء لمزود خارجي (إيميل دلوقتي) بيتسجل log + metric (المدة، النتيجة، المزود)؛ وسجل التسليم التفصيلي للإشعارات في جدول الـ Outbox (الطلب التاني).

## Non-goals
لوحة إدارة لعرض/تصدير الـ audit (مرحلة الإدارة). Grafana/Prometheus للـ metrics. تنبيهات (alerts). الاحتفاظ طويل المدى/الأرشفة.

## Domain and invariants
- `AuditEntry` (SharedKernel): `Id`, `OccurredAtUtc` (IClock), `ActorUserId?`, `ActorType` (User/System), `Action` (مثال `identity.login.failed`)، `EntityType?`, `EntityId?`, `Changes` (jsonb قبل/بعد، الحقول الحساسة متخفية)، `TraceId`, `IpAddress`, `UserAgent`. ثوابت: append-only (مفيش Update/Delete من الكود)، الحقول الحساسة عمرها ما تتخزن (اختبار).
- قايمة الحقول الحساسة مركزية (`password`, `passwordHash`, `token`, `refreshToken`, `code`, `pepper`, `secret`...) وبتستخدمها اللوجز والـ audit مع بعض.

## Contracts
- `IAuditLog.RecordAsync(action, entityType?, entityId?, details?)` في `SharedKernel.Abstractions` (الـ actor والـ trace والـ IP بيتملوا لوحدهم).
- `[Audited]` على الـ Entity ← `AuditTrailInterceptor` يسجل التغييرات تلقائياً في نفس الـ SaveChanges (نفس الـ transaction).
- أحداث Identity المسجلة: login.succeeded/failed/locked_out، password.changed/reset، session.revoked، session.reuse_detected، email.confirmed.
- مفيش Endpoints جديدة في المرحلة دي.

## Persistence and migration
Schema `audit` وجدول `audit_entries` (index: `occurred_at desc`، `actor_user_id`، `entity_type, entity_id`). كل موديول بيكتب الـ audit من خلال الـ interceptor على نفس الـ connection بتاعته، في جدول مشترك `audit.audit_entries` (DbContext صغير `AuditDbContext` + إضافة الصفوف في نفس الـ transaction). الـ Migration مع C1. التراجع: إسقاط الـ schema.

## Security and isolation
إخفاء البيانات في كل مكان (Serilog destructuring policy + enricher، والـ audit)، وطلبات الـ HTTP مبتتسجلش بالـ body أو الهيدرز. Seq محمي بباسورد أدمن من ملف `.env` مش متتبع في git، ومتاح على localhost بس في التطوير. الـ audit مبيتعدلش من أي API.

## Errors and messages
مفيش مفاتيح أخطاء جديدة للعميل. فشل Seq أو OTLP مايوقفش الـ API (اللوجز بتنزل Console كمان). فشل كتابة الـ audit = فشل العملية (نفس الـ transaction) عشان مفيش عملية أمان من غير أثر.

## Test plan
- Unit: الإخفاء (كل مفتاح حساس بيتخفى، الإيميل `m***@example.com`)، الـ enricher.
- Integration (PostgreSQL): `[Audited]` بيسجل قبل/بعد في نفس الـ transaction والـ rollback بيشيل الاتنين؛ login فاشل/ناجح بيكتب audit؛ مفيش باسورد أو توكن في أي صف.
- Logging: sink اختبار بيتأكد إن `traceId` و `userId` موجودين وإن مفيش أسرار في الرسايل.
- معماري: `IAuditLog` في SharedKernel من غير EF.

## Time and dependencies
الوقت من `IClock`. باكدجز جديدة (Directory.Packages.props، محتاجة موافقتك كملف محمي): Serilog.AspNetCore، Serilog.Sinks.Seq، Serilog.Enrichers.*، OpenTelemetry.Extensions.Hosting، OpenTelemetry.Instrumentation.AspNetCore/Http، Npgsql.OpenTelemetry، OpenTelemetry.Exporter.OpenTelemetryProtocol. كلها بإصدارات ثابتة وتتفحص بـ `dotnet list package --vulnerable`.

## Documentation plan
مستند جديد `SouqSharm-BackEnd/SouqSharm/docs/build/11-observability-and-audit.md`، وتحديث `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md` (Seq و OTLP)، وسطر في `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
`docker compose up -d` يشغّل Seq على `http://localhost:8081` (واجهة) و `5341` (استقبال). الإعدادات `Observability:Seq:Url` و `Observability:Otlp:Endpoint`؛ لو فاضيين اللوجز Console بس. التراجع: شيل `AddObservability()` من الـ Host، والـ audit interceptor من الموديولز.
