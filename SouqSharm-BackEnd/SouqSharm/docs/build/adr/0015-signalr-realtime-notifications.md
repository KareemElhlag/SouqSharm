# ADR-0015 — إشعارات لحظية عبر SignalR (حفظ أولًا، دفع Best-Effort)

- **الحالة:** معتمد — 2026-12-11 (KaRim: المرحلة 2 من مهمة إشعارات SouqSharm؛ المرحلة 1 في ADR-0014)

## السياق
بعد ADR-0014 بقى الإشعار بيتحفظ في الـ Inbox (`notifications.notifications`) وبيتبعت إيميله عبر الـ Outbox، لكن العميل ما يعرفش إلا لما يسأل (`GET /api/notifications` + عداد غير المقروء). الفرونت والموبايل لسه فاضيين، فالـ Hub عقد للعميل القادم. المصادقة الحالية JWT بـ ES256: الـ Bearer header للموبايل وكوكي الوصول للويب، والتحقق صارم وبيشمل إن الـ Session لسه نشطة، والهوية في Claim اسمها `sub`.

## القرار
| الموضوع | الاختيار | السبب |
|---|---|---|
| الـ Hub | `NotificationsHub` في `NotificationCenter.Api/Realtime` على `/hubs/notifications`، `[Authorize]`، **من غير أي Methods يقدر العميل يندهها** | Server-to-client بس: مفيش بث، مفيش اشتراك في إشعارات غيرك، ومفيش userId بييجي من العميل أصلًا |
| العزل | الدفع بـ `IHubContext.Clients.User(ownerId)`، والهوية من `SubClaimUserIdProvider` بيقرا Claim الـ `sub` من التوكن المتحقق منه | الـ Default بتاع SignalR بيدور على `NameIdentifier` اللي توكناتنا ما بتحملهاش (`MapInboundClaims=false`)، فمن غيره الدفع كان هيروح لولا حد بصمت. كل أجهزة المستخدم تستلم، وغيره لأ |
| توكن الـ WebSocket | المتصفح ما يقدرش يبعت Header على WebSocket، فـ `?access_token=` مقبول **تحت مسار الـ Hub بس** (`HubAccessToken` في Api.Shared، بيستخدمه Identity لقراءة التوكن وNotificationCenter لرسم المسار) | نفس التحقق الكامل (توقيع/Issuer/Audience/عمر/Session نشطة)؛ الـ REST API ما بيقبلش توكن في الـ Query أبدًا (مُختبَر). الويب على نفس الموقع يقدر يستخدم الكوكي، والموبايل الـ Header. التوكن عمره 15 دقيقة، والـ Request Logging بيكتب المسار من غير Query، ووسم `url.query` في الـ Traces بيتنقح لـ `access_token=REDACTED` قبل أي Exporter |
| نقطة الدفع | `NotificationService` بعد `SaveChanges` الناجح: الإشعار يتحفظ الأول وبعدين يتدفع. جوه ترانزاكشن الـ Dispatcher (اللي سياق الإشعارات منضم لها Ambient) الدفع بيستنى الـ Commit عبر `TryEnqueuePostCommitAction` | مفيش إشعار وهمي لصف Rollback مسحه، ومفيش دفع قبل ما الصف يبقى قابل للقراءة من الـ API |
| الضمان | **Best-Effort**: فشل/غياب SignalR ما يفشلش الحفظ ولا يعيد الإيميل (بيتسجل Warning وبيتبلع في الـ Pusher وفي الخدمة) | مصدر الحقيقة الـ Inbox؛ العميل اللي كان Offline أو فاته دفع بيجيب اللي فاته من `GET /api/notifications` بعد إعادة الاتصال، وبيزامن العداد من `unread-count` |
| حدود الأمان | `MaximumReceiveMessageSize=32KB`، `MaximumParallelInvocationsPerClient=1`، `EnableDetailedErrors=false`، والـ Rate Limiter العام شغال على الـ Negotiate | العميل الشرعي بيبعت Ping بس؛ أي حاجة أكبر من كده عدائية أو Bug |
| التوسع | Redis Backplane (`Microsoft.AspNetCore.SignalR.StackExchangeRedis` 11.0.1) **اختياري بالتكوين**: `Notifications:Realtime:RedisConnectionString` فاضي (الافتراضي المتتبع) = نسخة واحدة بتخدم اتصالاتها؛ مليان = Backplane | من غير Backplane، دفع من نسخة ما يوصلش لاتصال ماسكاه نسخة تانية. التفعيل إعدادات بس، من غير تغيير كود |
| قطع الاتصال عند إلغاء الجلسة | كل اتصال بيتسجل تحت `sid` التوكن (`SessionConnectionRegistry`)، وحدث `SessionRevoked` (بيترفع من `UserSession.Revoke` في كل مسارات الإلغاء) بيوصله مستهلك Identity عبر الـ Outbox فينادي `IRealtimeSessionDisconnector` يجهض اتصالات الجلسة دي بس؛ عبر النسخ بنشر الـ `sid` على قناة Redis Pub/Sub خاصة (`<prefix>:session-revoked`) لما الـ Backplane مفعّل | نقطة اختناق واحدة بتغطي كل أسباب الإلغاء الحالية والمستقبلية من غير لمس كل موقع إلغاء، وبعد الـ Commit بضمان الـ Outbox؛ وجلسات المستخدم التانية ما تتأثرش لأن المفتاح هو الجلسة مش المستخدم |

## عقد العميل (للفرونت/الموبايل القادم)
- الاتصال: `HubConnectionBuilder().withUrl("/hubs/notifications", { accessTokenFactory: () => accessToken })` — أو الكوكي على نفس الموقع. إعادة اتصال تلقائية مسؤولية العميل، وبعد كل إعادة اتصال يجيب `GET /api/notifications` + `unread-count` للمزامنة (الدفع ممكن يفوته وهو Offline، ومفيش Replay).
- حدث واحد بس من السيرفر: `notificationReceived`، والـ Payload نفس شكل عنصر الـ Inbox بالظبط:

```json
{ "id": "…", "type": "COM.Order.Requested", "title": "…", "body": "…",
  "data": null, "createdAtUtc": "2026-12-11T00:00:00+00:00", "readAtUtc": null }
```

  `type` هو مفتاح القالب، والعنوان/النص مترجمين بلغة المستخدم زي ما اتحفظوا (مفيش باراميترز قالب منفصلة في النظام الحالي)، `data` هو JSON العميل الاختياري (مرجع كيان/لينك) ولسه `null` لحد ما منتج يملاه، والدفع الجديد دايمًا `readAtUtc=null`. مفيش معرف مستلم ولا بيانات شخصية في الـ Payload.
- العميل ما يندهش أي Method على الـ Hub (مفيش)، وتعليم القراءة يفضل عبر REST (`POST /api/notifications/{id}/read`).

## تفعيل Redis عند التوسع لأكتر من نسخة API
1. شغّل Redis (أي نسخة مدعومة من StackExchange.Redis) وخليه يوصل لكل نسخ الـ API.
2. على **كل** نسخة حط نفس القيمة من البيئة/الأسرار، مش في ملف متتبع: `Notifications__Realtime__RedisConnectionString=<connection string>`، ولو أكتر من بيئة بتشارك Redis واحد ميّز `Notifications__Realtime__RedisChannelPrefix` لكل بيئة.
3. أعد تشغيل النسخ. من اللحظة دي الدفع من أي نسخة يوصل لاتصالات أي نسخة. غياب القيمة ما بيكسرش التشغيل المحلي/الأحادي.
4. ملحوظة تشغيل: الـ Backplane بينقل الدفع بس؛ موثوقية الإشعار نفسه من الداتابيز (Inbox + Outbox بـ SKIP LOCKED) زي ما هي، فمفيش حاجة تانية تتغير للتوسع.

## حدود الضمان (مقصودة وموثقة)
- الدفع ممكن يضيع (Offline، كراش بعد الـ Commit قبل الدفع، Redis واقع) ومفيش إعادة محاولة للدفع نفسه؛ التعويض هو مزامنة الـ Inbox بعد إعادة الاتصال. ده مقصود: إعادة دفع موثوقة كانت هتحتاج Outbox تاني للـ Realtime، والـ Inbox موجود أصلًا.
- ترتيب الدفعات مش مضمون صارمًا مع Retries/نسخ متوازية؛ العميل يرتب بـ `createdAtUtc`/`id` ويدمج بالـ `id` (إعادة تسليم الإيفنت نفسها ما بتكررش الدفع — سجل `domain_event_processed` بيقفلها — لكن الدفعة ممكن توصل العميل وهو بيزامن الـ Inbox فيشوف نفس الإشعار من الطريقين؛ الدمج بالـ `id` بيحسمها).
- إلغاء Session (Logout/Revoke بكل أسبابه) بيمنع اتصالات جديدة فورًا (فحص الـ Session في التحقق)، وبيقطع الاتصالات المفتوحة أصلًا بتاعة نفس الـ Session: حدث `SessionRevoked` بيعدي في الـ Outbox بعد الـ Commit (تسليم At-Least-Once، والقطع Idempotent) لمستهلك في Identity بينادي `IRealtimeSessionDisconnector`، وكل اتصال حي متسجل تحت الـ `sid` بتاعه في `SessionConnectionRegistry` فبيتقطع هو بس وباقي جلسات نفس المستخدم تفضل شغالة. القطع مش لحظي بمعنى نفس الـ Request: بيحصل مع تسليم الإيفنت (Poll الـ Worker كل ثانيتين افتراضيًا)، فدفعة ممكن توصل في النافذة الصغيرة دي قبل القطع. اتصال بيصادق لحظة الإلغاء بيترفض عند التسجيل (Tombstone ساعة واحدة). مع Redis Backplane، الـ Session الملغية بتتنشر كمان على قناة Pub/Sub خاصة بينا (`<prefix>:session-revoked`، نفس Redis ونفس الـ Prefix) وكل نسخة تقطع اتصالاتها المحلية المطابقة؛ من غير Redis فيه نسخة واحدة والقطع المحلي هو الكل. قناة الـ Redis دي — زي الـ Backplane نفسه — لسه ما اتجربتش ضد Redis حي (مفيش صورة Redis متاحة محليًا وقت التنفيذ)، فأول تشغيل متعدد النسخ لازم يتحقق منها حيًا؛ فشل النشر بيرمي Exception فالـ Outbox يعيد تسليم الإيفنت بدل ما يسيب نسخ تانية متصلة بصمت.
- الرجوع بالكود بس آمن: مفيش Migration جديدة.

## بدائل مرفوضة
- **Groups لكل مستخدم يديرها العميل:** أي عميل يقدر ينضم لجروب غيره لو الاسم معروف؛ `Clients.User` بهوية التوكن بيقفل الباب ده بنيويًا.
- **الدفع قبل/أثناء الحفظ:** إشعار وهمي عند Rollback، وعميل يقرا Inbox ما يلاقيهوش.
- **Outbox موثوق للدفع اللحظي:** تعقيد مكرر؛ الـ Inbox هو السجل الدائم والمزامنة بعد الاتصال بتغطي الفقد.
- **Azure SignalR Service:** اعتماد سحابي مش موجود في البنية الحالية؛ Redis Backplane بيشتغل في أي استضافة.
- **طلب قطع من العميل عبر الـ Backplane:** `IHubContext` يقدر يبعت بس عبر الـ Backplane، ما يقدرش يجهض اتصال على نسخة تانية؛ ورسالة Client Method تطلب من العميل يفصل مش إنفاذ (عميل عدائي يتجاهلها ويكمل يستلم دفع `Clients.User`). عشان كده القطع عبر النسخ بقناة Pub/Sub خاصة والنسخة المالكة للاتصال هي اللي تجهضه.
