<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: محتاجين نعمل النوتيفيكيشنز في الشيرد (المرحلة الأولى: محرك إشعارات + In-App + نقل الإيميل لطابور دائم، القوالب ملفات مع الكود)

## Plan conformance
<!-- Does the diff implement exactly the approved plan? Anything added, dropped or changed without a recorded reason? -->
اتنفذ زي الخطة: 4 مشاريع تحت src/SharedServices/NotificationCenter، In-App (قايمة/عداد/قراءة/قراءة الكل)، Outbox دائم بدل الطابور اللي في الذاكرة (اتشال ChannelOutgoingMessageQueue و OutgoingMessageDispatcher)، قوالب *.notifications.json بتتراجع وقت التشغيل، تنظيف يومي، وأول قالب ID.Password.Changed (In-App + Email). انحراف واحد مقصود: أخطاء القوالب (قالب مش موجود/متغير ناقص) بقت Exceptions (أخطاء برمجة) مش مفاتيح NTF.Template.* في الكتالوج، لأنها عمرها ما توصل للعميل كرد طبيعي؛ اتسجل كقرار.

## Architecture and layering
<!-- Layer boundaries, ownership, naming, reuse of existing building blocks, no business rules in controllers. -->
Domain على SharedKernel بس، Application على Domain + Contracts، Infrastructure فيه EF و BackgroundServices، Api فيه الموديول والـ Controller. قواعد جديدة في DependencyRulesTests (16 قاعدة) و ControllerSecurityTests بقت تشمل NotificationsController. Identity بيكلم المحرك من خلال العقد بس (INotificationService/IOutgoingMessageQueue) وبينفذ INotificationRecipientDirectory في Infrastructure؛ مفيش اعتماد بين الاتنين (اختبار). مشروع SharedServices.Notifications فضل للـ Providers بس.

## Correctness and invariants
<!-- Each invariant from the plan and the test that pins it; concurrency, idempotency, edge cases. -->
OutboxMessage: Pending ← Sent/Dead/Expired نهائية (Exception لو اتغيرت تاني)، المحاولات والـ back-off، مسح السر في أي حالة نهائية، الرسالة المنتهية مبتتبعتش: 5 اختبارات Domain + 5 على PostgreSQL حقيقي منهم اتنين Dispatchers في نفس اللحظة مبيبعتوش نفس الرسالة مرتين (FOR UPDATE SKIP LOCKED). Notification.MarkRead بيحتفظ بأول وقت. التسليم at-least-once (crash بين الإرسال والحفظ ممكن يكرر) متوثق.

## Security and isolation
<!-- Authorization, owner/store isolation, validation, secrets, logs without personal data, abuse cases. -->
كل Endpoint عليه [Authorize] والمستخدم من التوكن؛ إشعار حد تاني = 404 (اختبار)، وقايمة الغريب فاضية. أكواد OTP بتتمسح من outbox_messages بعد الإرسال/الانتهاء/الموت (اختبار)، والـ Logs بتخفي المستلم. المحتوى في الإيميل HTML-encoded (اختبار). مفيش Endpoint بيعمل إشعارات من برا.

## Contracts and errors
<!-- Request/response and error codes match the plan; catalog entries in all languages; backward compatibility. -->
IOutgoingMessageQueue اتوسع بـ OutgoingMessageOptions (انتهاء + سر) مع إبقاء التوقيع القديم (default interface methods)، فمفيش كسر. عقد جديد INotificationRecipientDirectory. أخطاء جديدة NTF.Notification.NotFound و NTF.Recipient.NotFound في NotificationCenter.errors.json بالتلات لغات. ردود الـ API: PagedList<NotificationView> و {count} و 204.

## Time, performance and reliability
<!-- IClock only; queries bounded; timeouts, retries, cancellation; no N+1. -->
الوقت من IClock في كل مكان (verify نضيف). الـ Dispatcher: دفعات 20، بيصحى فوراً بالـ signal أو كل ثانيتين، كل رسالة لوحدها ومفيش رسالة بتوقف الباقي، وفشل الجولة بيتسجل ومبيوقفش الخدمة. Indexes: (user_id, read_at_utc, created_at_utc) و (status, next_attempt_at_utc) و (status, completed_at_utc). القايمة محدودة بـ 50.

## Tests
<!-- What was added/changed, what the run showed, what is still untested and why. -->
Rebuild 21/21 من غير تحذيرات، و 349/349 (كان 311): 15 اختبار جديد في SouqSharm.SharedServices.NotificationCenter.Tests، و 4 API في NotificationsApiTests، و 16 قاعدة معمارية. كل اختبارات الـ OTP فضلت خضرا على الـ Outbox الجديد. مش متختبر: التنظيف اليومي (RunOnceAsync) والـ SMS (مفيش مزود).

## Findings and decisions
<!-- Each finding as defect / gap / decision, and how it was handled (fixed, accepted with owner, deferred). -->
قرار: أخطاء القوالب Exceptions (أعلاه). فجوة: NotificationRequest مفيهوش Data للعميل (لينك/معرف) ← المرحلة الجاية. فجوة: مفيش اختبار لـ NotificationCleanup ← متبقي. فجوة: الـ Migrations (C1) لسه، والجدول الجديد بيتعمل بـ CreateTables في الاختبارات. مفيش Defects مفتوحة.
