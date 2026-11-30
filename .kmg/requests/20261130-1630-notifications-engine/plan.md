<!-- CREATE-FEATURE PLAN: notifications engine (phase 1). -->
# Plan: محرك الإشعارات (المرحلة الأولى) — In-App + طابور دائم + قوالب ملفات

## Goal and scope
محرك إشعارات واحد تستخدمه كل الموديولز من خلال العقد المشترك `INotificationService` (موجود في `SharedServices.Contracts`). الموديول يقول "ابعت القالب X للمستخدم Y بالمتغيرات دي"، والمحرك يختار اللغة والقنوات ويحفظ ويبعت.
المرحلة دي فيها: قناة **In-App** (مركز إشعارات: قايمة، مقروء/غير مقروء، عداد)، و**طابور دائم (outbox)** في PostgreSQL بدل الطابور اللي في الذاكرة (بيقفل ملاحظة H3: الإيميلات مبتضيعش لو السيرفر وقع)، و**سجل تسليم** لكل رسالة (الحالة، المحاولات، المزود، الخطأ)، و**قوالب ملفات** بالـ 3 لغات، و**تنظيف** دوري للقديم (جزء من H4). الإيميل الحالي (SMTP / log) يتنقل على الطابور الدائم.

## Non-goals
Push و SMS و WhatsApp (العقود موجودة، هتتضاف كـ Adapters بعدين). تفضيلات المستخدم للقنوات. القوالب في قاعدة البيانات ولوحة إدارة. الإرسال اللحظي (SignalR): العميل بيسأل عن العداد. الجدولة والأولويات المتقدمة وتتبع التكلفة.

## Domain and invariants
مكان الكود (قرار Karim، ADR-0010): تحت `src/SharedServices/NotificationCenter` بالطبقات الأربعة: `SouqSharm.SharedServices.NotificationCenter.Domain` و `.Application` و `.Infrastructure` و `.Api`. مشروع `SharedServices.Notifications` الحالي ممنوع عليه EF (قاعدة معمارية) فيفضل للـ Providers بس (SMTP، log). "مشترك" يعني: العقد في `SharedServices.Contracts` وكل الموديولز بتستخدمه، ومحدش يكلم الـ Providers مباشرة.
- `Notification` (In-App): `Id`, `UserId`, `TemplateKey`, `Title`, `Body` (متترجمين بلغة المستخدم وقت الإنشاء), `Data` (jsonb: رابط/معرفات), `CreatedAtUtc`, `ReadAtUtc?`. ثوابت: ملوش غير صاحب واحد، `MarkRead` مرة واحدة (التانية مفيش تغيير)، العنوان والنص مش فاضيين.
- `OutboxMessage`: `Id`, `Channel` (Email/Sms/...), `Recipient`, `Payload` (jsonb), `Status` (Pending → Sending → Sent | Failed(retry) → Dead | Expired), `Attempts`, `NextAttemptAtUtc`, `ExpiresAtUtc?`, `LastError`, `Provider`, `CorrelationId`, `SentAtUtc`. ثوابت: الانتقالات بالترتيب ده بس، أقصى محاولات 5 بعدها Dead، رسالة منتهية الصلاحية (OTP بعد 10 دقايق) متتبعتش، و**المحتوى الحساس (أكواد OTP) بيتمسح** من `Payload` بعد الإرسال أو الموت.
- الوقت كله من `IClock`. كل اختبار invariant له اختبار Domain.

## Contracts
- `INotificationService.NotifyAsync(NotificationRequest)` (موجود): بيتحقق إن القالب موجود والمتغيرات كاملة، يجيب بيانات المستلم من `INotificationRecipientDirectory` (عقد جديد في Contracts، Identity بينفذه: الإيميل والموبايل واللغة)، يعمل صف In-App و/أو صف Outbox للإيميل حسب قنوات القالب.
- `IOutgoingMessageQueue` (موجود، بيستخدمه الـ OTP): نفس العقد، التنفيذ الجديد بيكتب في الـ Outbox (مع `ExpiresAtUtc` = مدة صلاحية الكود ومحتوى حساس).
- Endpoints (`[Authorize]`, المستخدم من الـ Claims بس، مفيش userId في الطلب):
  - `GET /api/notifications?unreadOnly=&page=&pageSize=` → صفحة (أحدث الأول، pageSize أقصى 50).
  - `GET /api/notifications/unread-count` → `{ count }`.
  - `POST /api/notifications/{id}/read` → 204، إشعار حد تاني أو مش موجود → `404 NTF.Notification.NotFound`.
  - `POST /api/notifications/read-all` → 204.
- أول استخدام حقيقي: `ID.Password.Changed` يبقى قالب (In-App + Email) بدل الرسالة المكتوبة في الكود.

## Persistence and migration
Schema جديد `notifications`: جدول `notifications` (index: `user_id, read_at, created_at desc`)، وجدول `outbox_messages` (index: `status, next_attempt_at`؛ `payload jsonb`). `NotificationsDbContext : ModuleDbContext`. الـ Migration بتتعمل مع C1 (لسه محتاجة `dotnet ef` على جهازك)؛ الاختبارات بـ `EnsureCreated` لحد كده. التراجع: إسقاط الـ schema بس، مفيش أي جدول تاني بيتأثر.

## Security and isolation
كل query في المركز متقيد بـ `UserId` من التوكن؛ إشعار حد تاني بيرجع 404 (مش 403). المتغيرات بتتعمل لها HTML-encode في الإيميل. أكواد OTP بتتمسح من الـ Outbox بعد الإرسال، والـ Logs بتخفي المستلم (الموجود حالياً). مفيش Endpoint بيكتب إشعارات من برا (الإنشاء من الكود بس). Rate limit العام كفاية للقراءة.

## Errors and messages
مفاتيح جديدة في `Notifications.errors.json` (en/ar/ru): `NTF.Notification.NotFound` (404)، `NTF.Template.Unknown` و `NTF.Template.MissingParameter` (أخطاء برمجة: 500 + log). كتالوج القوالب `*.notifications.json` لكل موديول (زي الأخطاء): لكل قالب `channels`، و `title`/`body`/`emailSubject`/`emailHtml` بالـ 3 لغات، و `{param}`. بيتراجع وقت التشغيل (اللغات كاملة، المتغيرات متطابقة في كل اللغات)، والتشغيل بيوقف لو فيه غلط.
الإعادة: 1، 5، 15، 60، 240 دقيقة، وبعدها Dead + log Error.

## Test plan
- Unit: انتقالات `OutboxMessage` (كل الحالات + المسح + الانتهاء)، `Notification.MarkRead`، تحقق كتالوج القوالب (لغة ناقصة، متغير ناقص، HTML-encode).
- Integration (PostgreSQL حقيقي): الـ Dispatcher بيبعت ويحدّث الحالة، فشل المزود ← إعادة ثم Dead، الرسالة المنتهية مبتتبعتش، صفين بيتسحبوا من instance واحدة بس (`FOR UPDATE SKIP LOCKED`).
- API: القايمة والعداد والقراءة، ومستخدم مايقدرش يقرا أو يعلّم إشعار غيره (عزل)، ومن غير توكن 401.
- الموجود: كل اختبارات الـ OTP لازم تفضل خضرا (بتقرا من `DevelopmentMessageLog`).
- معماري: الموديول الجديد يدخل في `DependencyRulesTests` (Domain نضيف، مفيش اعتماد على Identity).

## Time and dependencies
الوقت من `IClock` بس (الـ Dispatcher والانتهاء والتنظيف). الـ Dispatcher `BackgroundService` بيسحب دفعات (20) كل ثانيتين، بـ `CancellationToken`، وكل رسالة لوحدها (مفيش رسالة بتعطل الباقي). المزودين من `IProviderRegistry` الموجود. التنظيف كل يوم: المقروء أقدم من 90 يوم، والمبعوت أقدم من 30 يوم.

## Documentation plan
مستند جديد `SouqSharm-BackEnd/SouqSharm/docs/build/10-notifications.md`، وقرار `SouqSharm-BackEnd/SouqSharm/docs/build/adr/0010-notifications-engine.md`، وتحديث `SouqSharm-BackEnd/SouqSharm/docs/ArchitectureDesigns/04-shared-services.md`، وسطر في `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
`AddModule<NotificationCenterModule>()` في `Program.cs`. الإعدادات `Notifications:Outbox` (BatchSize, PollSeconds, MaxAttempts, Retention). التراجع: نرجع تنفيذ `IOutgoingMessageQueue` للطابور اللي في الذاكرة (سطر تسجيل واحد) ونشيل الموديول؛ مفيش بيانات تانية بتتأثر.
