# 10 — محرك الإشعارات (NotificationCenter)

> القرار: [ADR-0010](adr/0010-notifications-engine.md) للمحرك، و[ADR-0014](adr/0014-event-driven-notifications.md)، والدفع اللحظي SignalR في [ADR-0015](adr/0015-signalr-realtime-notifications.md) لنقل إشعارات البيزنس لمستهلكي Domain Events. المرحلة الأولى: In-App + طابور دائم (Outbox) + قوالب ملفات.

## الفكرة
أي موديول عايز يبلّغ مستخدم بيكلم عقد واحد مشترك، ومحدش بيكلم مزود الإيميل/SMS مباشرة:

| العقد (`SharedServices.Contracts`) | امتى |
|---|---|
| `INotificationService.NotifyAsync(...)` | إشعار صريح ليه قالب: المحرك بيختار اللغة والقنوات ويحفظ |
| `INotificationService.NotifyOnceAsync(request, consumer, eventId)` | صورة مستهلك الـ Domain Event: الإشعار وسجل `domain_event_processed` في حفظ واحد، فإعادة التسليم ما تكررش |
| `IOutgoingMessageQueue.QueueEmailAsync(message, new OutgoingMessageOptions(expiresAt, ContainsSecret: true))` | رسالة جاهزة (أكواد OTP): بتدخل الـ Outbox على طول |
| `INotificationRecipientDirectory` | الموديول اللي بيملك الحسابات (Identity) بيقول الإيميل والموبايل واللغة |

**إشعارات البيزنس مش نداءات صريحة:** كل إيفنت بيبلّغ ليه مستهلك `IDomainEventHandler<T>` في Application بتاع موديوله (17 مستهلك، ADR-0014 فيه جدول الجرد الكامل)، بيوصله الـ Domain Event Outbox بعد الـ Commit وبينده `NotifyOnceAsync`. النداء الصريح فضل لأكواد OTP بس (أسرار قصيرة العمر عبر `IOutgoingMessageQueue` بعد الـ Commit).

## المشاريع (`src/SharedServices/NotificationCenter`)
| المشروع | فيه |
|---|---|
| `….NotificationCenter.Domain` | `Notification` (عنصر في مركز الإشعارات)، `OutboxMessage` (رسالة خارجة + سجل تسليمها)، الأخطاء `NTF.*` |
| `….NotificationCenter.Application` | `NotificationService`، `OutboxMessageQueue`، `TemplateCatalog` + `EmailLayout`، أوامر واستعلامات المركز، `OutboxSettings` |
| `….NotificationCenter.Infrastructure` | `NotificationCenterDbContext` (schema `notifications`)، المستودعات، `OutboxDispatcher`، `NotificationCleanup` |
| `….NotificationCenter.Api` | `NotificationCenterModule` (`AddModule<NotificationCenterModule>()`)، `NotificationsController`، و`Realtime/` (الـ Hub والدفع اللحظي) |
| `SharedServices.Notifications` (موجود) | المزودين بس: `smtp` و `log` (Development) |

## مركز الإشعارات (In-App)
كل الـ Endpoints `[Authorize]`، والمستخدم من التوكن بس:

| Endpoint | الرد |
|---|---|
| `GET /api/notifications?unreadOnly=&page=&pageSize=` | `PagedList` (أحدث الأول، أقصى 50 في الصفحة): `id, type, title, body, data, createdAtUtc, readAtUtc` |
| `GET /api/notifications/unread-count` | `{ "count": n }` |
| `POST /api/notifications/{id}/read` | 204؛ إشعار حد تاني أو مش موجود ← `404 NTF.Notification.NotFound` |
| `POST /api/notifications/read-all` | 204 |

العنوان والنص بيتحفظوا مترجمين بلغة المستخدم وقت الإنشاء.

## الدفع اللحظي (SignalR)
`NotificationsHub` على `/hubs/notifications` (`[Authorize]`، من غير Methods للعميل): بعد ما الإشعار يتحفظ في الـ Inbox — وبعد الـ Commit لو الحفظ جوه ترانزاكشن الـ Dispatcher — بيتدفع لصاحبه بس (`Clients.User` بهوية `sub` من التوكن) بحدث `notificationReceived` وبنفس شكل عنصر الـ Inbox. الدفع Best-Effort: فشله ما يفشلش الحفظ ولا الإيميل، والعميل بيزامن من الـ API بعد إعادة الاتصال. توكن الـ WebSocket بييجي `?access_token=` على مسار الـ Hub بس. التوسع لأكتر من نسخة: `Notifications:Realtime:RedisConnectionString` من البيئة/الأسرار (فاضي = نسخة واحدة). العقد الكامل وحدود الضمان: [ADR-0015](adr/0015-signalr-realtime-notifications.md).


إلغاء جلسة بيقطع اتصالاتها الحية كمان، مش بيمنع الجديد بس: كل اتصال متسجل تحت `sid` التوكن، وحدث `SessionRevoked` (Logout، Logout من كل الأجهزة، إنهاء جهاز تاني، تغيير/تصفير كلمة السر للجلسات التانية، Refresh Token مسروق، تعطيل حساب، حد الجلسات، إلغاء إداري) بيعدي في الـ Outbox بعد الـ Commit لمستهلك Identity بينادي `IRealtimeSessionDisconnector` فيجهض اتصالات الجلسة الملغية بس — جلسات نفس المستخدم التانية تفضل متصلة وتستلم. القطع بيحصل مع تسليم الإيفنت (Poll كل ثانيتين افتراضيًا) مش في نفس الـ Request، واتصال بيصادق لحظة الإلغاء بيترفض عند التسجيل (Tombstone ساعة). مع Redis Backplane الـ `sid` بيتنشر على قناة `<prefix>:session-revoked` وكل نسخة تقطع المحلي عندها؛ من غير Redis القطع محلي لنسخة واحدة. التفاصيل والحدود في ADR-0015.
## تدفق الإشعار من الحدث للعميل وحدود الضمان
1. الـ Aggregate يرفع Domain Event، وبيتحفظ في `platform.domain_event_outbox` في نفس ترانزاكشن القرار (ADR-0013) — مفيش إشعار قبل الـ Commit ومفيش Dual-Write.
2. الـ Worker يسلّم الإيفنت بعد الـ Commit لمستهلكه في موديوله (تسليم At-Least-Once، إعادة بتراجع أسي، و`Dead` بعد 10 محاولات).
3. المستهلك يحدد المستلم والقالب والباراميترز (بيانات وقت الإرسال من الـ Aggregate أو Contracts، والسبب/الفاعل من الإيفنت نفسه) وينده `NotifyOnceAsync`.
4. المحرك يحفظ في SaveChanges واحد بينضم لترانزاكشن الـ Dispatcher: صف الـ Inbox، وصف إيميل الـ Outbox لو القالب عليه Email، وسجل `domain_event_processed` — الكل Commit أو Rollback مع بعض.
5. بعد الـ Commit بس: الدفع اللحظي SignalR لصاحب الإشعار، وإيقاظ مرسل الإيميل (الاتنين Post-Commit؛ الـ Rollback ما بيرنّش ولا واحد).
6. مرسل الإيميل يبعت من الـ Outbox بـ `SKIP LOCKED` ويسجل النتيجة على الصف.

حدود الضمان باختصار: صف الـ Inbox والإيميل المجدول **مرة واحدة** لكل إيفنت ومستهلك (إعادة التسليم ما بتكررش ولا واحد فيهم، لأن سجل المعالجة بيتحفظ معاهم ذريًا)؛ إرسال الإيميل نفسه At-Least-Once (كراش بين الإرسال وتسجيله ممكن يكرر الإيميل)؛ الدفع اللحظي Best-Effort من غير إعادة (المزامنة من الـ Inbox بعد إعادة الاتصال هي التعويض)؛ والترتيب الصارم مش مضمون مع الـ Retries أو تعدد النسخ. أكواد OTP برا التدفق ده بقرار موثق (ADR-0014): أسرار قصيرة العمر بتتجدول صراحة بعد الـ Commit عبر `IOutgoingMessageQueue` ومش بتتحول لـ Domain Events أبدًا.

## الـ Outbox (طابور دائم + سجل تسليم)
جدول `notifications.outbox_messages`: `channel, recipient, payload, status, attempts, next_attempt_at_utc, expires_at_utc, completed_at_utc, provider, last_error, template_key`.

| الحالة | معناها |
|---|---|
| `Pending` | مستنية دورها (أو إعادة بعد فشل) |
| `Sent` | اتبعتت (والمزود متسجل) |
| `Dead` | فشلت `MaxAttempts` مرات (Log بمستوى Error) |
| `Expired` | فات وقتها (كود OTP انتهى) فمبتتبعتش |

- `OutboxDispatcher`: كل جولة بتحجز لحد 20 رسالة بـ `FOR UPDATE SKIP LOCKED` (لو فيه أكتر من نسخة من الـ API، محدش بيبعت نفس الرسالة مرتين)، وكل رسالة لوحدها. بيصحى بعد الـ Commit لما رسالة تتحفظ (الإشارة Post-Commit لو الحفظ جوه ترانزاكشن الـ Dispatcher)، أو كل ثانيتين.
- الإعادة بعد 1، 5، 15، 60، 240 دقيقة، وبعدها `Dead`.
- **الأسرار:** أي رسالة `ContainsSecret` (أكواد OTP) بيتمسح محتواها (`{}`) أول ما توصل لحالة نهائية.
- التسليم **at-least-once**: لو السيرفر وقع بين الإرسال والحفظ ممكن الرسالة تتبعت مرتين (أحسن من إنها تضيع).
- **لازم مزود إيميل:** من غيره التشغيل بيوقف. SMS اختياري (من غير مزود الرسالة بتفشل لحد ما تبقى `Dead`).
- `NotificationCleanup` كل يوم: المقروء أقدم من 90 يوم، والـ Outbox النهائي (`Sent`/`Dead`/`Expired` من `completed_at_utc`) أقدم من `CompletedMessageRetentionDays` (30 يوم). قرار 2026-12-11 (مرحلة تنظيف احتفاظ الـ Domain Event Outbox، ADR-0013): سياسة الـ `Dead` بتاعة إيفنتات الدومين (90 يوم للفحص اليدوي) **ما اتطبقتش هنا** — صف الإيميل سجل تسليم شايل مستلم ومحتوى، والإشعار نفسه سجل Inbox منفصل بيقعد 90 يوم مقروء، فإطالة الـ `Dead` كانت هتطوّل احتفاظ بيانات شخصية من غير أداة Replay. جدولا إيفنتات الدومين (`platform.domain_event_outbox`/`domain_event_processed`) ليهم تنظيفهم المنفصل بدفعات محدودة: `Dispatched` و`processed` بعد 30 يوم (والـ `processed` بس لو الإيفنت مش `Pending`)، و`Dead` بعد 90 يوم من `dead_at_utc`، والـ `Pending` ما بيتمسحش أبدًا — التفاصيل والمقايضات في ADR-0013. الحذف نفسه بقى بدفعات محدودة (2026-12-11، إغلاق المتبقي الموثق): كل دفعة جملة `DELETE` واحدة لحد `CleanupBatchSize` (500) صف الأقدم أولًا بتحجز صفوفها بـ `FOR UPDATE SKIP LOCKED` — نفس نمط الـ Dispatchers وتنظيف إيفنتات الدومين — فنسخ الـ API المتعددة بتنضف دفعات منفصلة والقفل عمره دفعة واحدة، والتشغيل بيقف عند `CleanupMaxBatchesPerRun` (200 دفعة/فئة) ويسجل تحذير والباقي للتشغيل الجاي. سياسة الاحتفاظ ما اتغيرتش: غير المقروء والـ `Pending` ما بيتمسحوش أبدًا مهما كان عمرهم، وصف نهائي من غير `completed_at_utc` يفضل (عمر مجهول). القيمتين في قسم `Notifications:Outbox` (افتراضيات في الكود، مش في `appsettings.json` المتتبع) وأي قيمة غير موجبة بتوقف التشغيل. التيستس: `NotificationCleanupTests` على PostgreSQL حقيقية (حدود الاحتفاظ، غير المقروء/الـ `Pending`/مجهول العمر يفضلوا، سقف الدفعات يسيب الباقي للتشغيل الجاي، تشغيل تاني ما يمسحش حاجة).

## القوالب (`*.notifications.json`)
كل موديول عنده ملف (Identity: `src/Modules/Identity/SouqSharm.Identity.Domain/Notifications/Identity.notifications.json`) بيتنسخ للـ output:
```json
{ "module": "Identity", "version": "1.0.0", "templates": {
  "ID.Password.Changed": { "channels": [ "InApp", "Email" ],
    "title": { "en": "…", "ar": "…", "ru": "…" },
    "body":  { "en": "… {time} …", "ar": "… {time} …", "ru": "… {time} …" } } } }
```
بيتراجع وقت التشغيل، و**التشغيل بيوقف** لو: لغة ناقصة، أو `{متغير}` مختلف بين اللغات، أو قناة مش مدعومة، أو مفتاح متكرر. قالب مش موجود أو متغير ناقص وقت الإرسال = خطأ برمجة (Exception). الإيميل بيتبني من العنوان والنص في `EmailLayout` (RTL للعربي، وكل النص HTML-encoded). المفاتيح ثابتة في كود الموديول (`IdentityNotifications.PasswordChanged`).

## الإعدادات
```json
"Notifications": { "Outbox": { "BatchSize": 20, "PollSeconds": 2, "MaxAttempts": 5, "RetryMinutes": [1, 5, 15, 60, 240],
                               "ReadNotificationRetentionDays": 90, "CompletedMessageRetentionDays": 30,
                               "CleanupBatchSize": 500, "CleanupMaxBatchesPerRun": 200 },
                   "Realtime": { "RedisConnectionString": "", "RedisChannelPrefix": "souqsharm-signalr" } }
```
أي قيمة صفر أو سالبة بتوقف التشغيل.

## إضافة إشعار جديد
1. **القالب:** مفتاح ثابت في كود الموديول (`XxxNotifications.Something` في Domain) + نص بالتلات لغات (ar/en/ru) في `Xxx.notifications.json`، بنفس `{المتغيرات}` في كل لغة، و`channels` صريحة (`InApp` لوحده أو مع `Email`). اختبار المعمارية `NotificationTemplateTests` بيراجع المفتاح والنصوص تلقائيًا، والتشغيل بيوقف لو القالب ناقص أو متغير مختلف بين اللغات.
2. **الإيفنت:** لو مش موجود، Domain Event يترفع من الـ Aggregate وقت القرار، وشايل اللي المستهلك محتاجه ومش هيعرف يجيبه بعدين بنفس المعنى: معرفات الكيانات، والسبب، والفاعل لو الصمت/الإشعار بيفرق حسب مين عمل الفعل (زي `BookingStatusChanged.ActorId`). الإيفنتات القديمة الـ `Pending` مش هتتسلّم لمستهلك اتسجل بعدها (ADR-0013/0014)، فالنشر يراعي تصفية الـ Pending لو الإشعار لازم يغطي اللي فات.
3. **المستهلك:** كلاس `DomainEventNotificationHandler<TEvent>` في Application بتاع موديول صاحب الإيفنت (بيتسجل تلقائيًا بالـ Assembly Scanning)، بيحدد المستلم — من الإيفنت، أو من الـ Aggregate، أو عبر Contracts موديول تاني (`IStoreDirectory`)، وممنوع يقرا Internals موديول غيره — وينده `NotifyOnceAsync` بالقالب والباراميترز المطابقة لمتغيرات القالب بالظبط. حالات الصمت المقصودة (مفيش مالك، فعل العميل نفسه، إلغاء عادي) ترجع من غير نداء؛ والـ Dispatcher بيسجل التسليم برضه فمش هتتعاد.
4. **ممنوعات:** مفيش نداء `NotifyAsync` صريح من Command Handler لإشعار بيزنس (ده بيعمل مسار مزدوج وبيضيع ضمان إعادة التسليم)، ومفيش كلام مباشر مع مزودي الإيميل/SMS، ومفيش أسرار (أكواد/روابط مؤقتة) في إيفنت أو قالب — الأسرار بس عبر `IOutgoingMessageQueue` بعد الـ Commit زي OTP.
5. **الاختبارات:** اختبار مستهلك (إيفنت ← مستلم وقالب وباراميترز صح، وحالات الصمت)، وإن إعادة تسليم نفس الإيفنت ما تعملش إشعار ولا إيميل تاني (نمط `NotifyOnceTests` وتيستات مستهلكي الموديولات)، ولو الإشعار بيعدي على الـ API فاختبار وصول زي `NotificationsApiTests`. الدفع اللحظي مش محتاج شغل إضافي: أي صف Inbox بيتدفع لصاحبه تلقائيًا بعد الـ Commit.

## مؤجل
Push و SMS و WhatsApp (العقود موجودة)، وتفضيلات المستخدم للقنوات، و `Data` للعميل (لينك/معرف) في `NotificationRequest`، والقوالب في قاعدة البيانات ولوحة إدارة، والأولويات والجدولة وتتبع التكلفة. دي قرارات منتج/قنوات جديدة مش بنود إغلاق صغيرة، ففضلت مؤجلة لحد ما تتطلب صراحة. الـ Migration مع C1.
