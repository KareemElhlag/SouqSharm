# ADR-0013 — Transactional Outbox للـ Domain Events

- **الحالة:** معتمد — 2026-12-11 (KaRim: إكمال بنود SouqSharm، المرحلة 3، مع استثناء صريح لإنشاء Migration الـ Outbox بسكربتات المشروع والتحقق على داتابيز مؤقتة)

## السياق
الأحداث كانت بتتنشر من الذاكرة بعد `SaveChanges`/الـ Commit (`DomainEventsInterceptor` القديم): كراش بعد الـ Commit أو فشل handler = حدث ضائع، ومفيش إعادة محاولة. التسجيل التلقائي للـ `IDomainEventHandler<T>` موجود من 2026-12-10، لكن صفر مستهلكي بيزنس، فدي اللحظة الصح لبناء التسليم الموثوق قبل ما أي حد يعتمد على الأحداث. الأنماط الموجودة: Notification Outbox (حالات + `SKIP LOCKED` + تراجع)، Integration Outbox في `platform` (غير مستخدم، وdual-write لأنه بيحفظ من سياقه الخاص)، وجدول الـ Audit المربوط في كل `DbContext` ومملوك لواحد بس (`ExcludeFromMigrations`).

## القرار
| الموضوع | الاختيار | السبب |
|---|---|---|
| مكان الجدول | جدول واحد `platform.domain_event_outbox` + `platform.domain_event_processed`، مربوطين في **كل** `ModuleDbContext` ومملوكين لـ `PlatformSettingsDbContext` بس (نفس نمط الـ Audit) | الذرية بتيجي من الإدخال بنفس سياق/اتصال/ترانزاكشن المنتج، مش من Schema الجدول؛ جدول واحد = Dispatcher واحد وترتيب FIFO واحد ومكان واحد لفحص الـ Dead، بدل 10 جداول و10 Dispatchers |
| الذرية | `DomainEventsInterceptor` بيضيف صف الـ Outbox لنفس الـ DbContext قبل الحفظ (`SavingChanges`)، والأحداث بتتمسح من الـ Aggregate بعد نجاح الحفظ بس | حفظ واحد عادي (EF بيغلّفه بترانزاكشن)، ترانزاكشن صريحة، وسياق منضم لـ Ambient Transaction (بيبدّل للاتصال المشترك قبل الحفظ) — الكل ذري؛ Rollback بيمسح الشغل والحدث معًا، ومفيش dual-write زي Integration Outbox |
| التسليم | `DomainEventOutboxDispatcher` + Worker في الـ Host: Claim بـ `FOR UPDATE SKIP LOCKED`، Batch 20، Poll ثانيتين (`DomainEvents:Outbox`) | نسخ متعددة ما تسلّمش نفس الصف معًا؛ كراش بعد الـ Commit ما يضيّعش الحدث لأنه صف محفوظ |
| إعادة المحاولة | تراجع أسي 5 ثواني يتضاعف لحد 5 دقائق، و`Dead` بعد 10 محاولات فاشلة مع `last_error` | فشل مستهلك ما يوقّعش الـ request الأصلي (التسليم بعد الـ Commit أصلًا)، والـ Dead بيقعد للفحص/الإعادة اليدوية بدل ما يضيع |
| التسلسل | نوع الحدث `Full.Name, Assembly` من غير Version + Payload JSON (`System.Text.Json`، الـ enums بأسمائها) + `EventId` هو الـ PK | مستقر ضد تغيير Version الـ Assembly وإعادة ترتيب الـ enum؛ اسم النوع وخصائص الـ Payload عقد محفوظ: إضافة بس، من غير إعادة تسمية/حذف طول ما فيه صفوف Pending |
| نوع غير معروف/تالف | ما يوقّعش الـ Worker: بيتسجل سبب، يعيد المحاولة، ويبقى `Dead` | صف واحد وحش ما يعطّلش باقي الأحداث |
| Idempotency | التسليم **At-Least-Once** (مش Exactly-Once أبدًا). جدول `domain_event_processed` بمفتاح `(consumer, event_id)`: الـ Dispatcher بيتخطى مستهلك سجّل نجاحه، و`IDomainEventIdempotency` بيخلي المستهلك اللي بيكتب يسجّل نفسه في نفس حفظ شغله | إعادة التسليم بعد نجاح جزئي ما تعيدش المستهلكين الناجحين؛ والـ helper بيقفل نافذة الكراش بين Commit المستهلك وتسجيل الـ Dispatcher |
| الترتيب | FIFO حسب وقت الحفظ بقدر الإمكان | الـ Retries والنسخ المتوازية ممكن تعيد الترتيب؛ المستهلك ما يعتمدش على ترتيب صارم |
| حدث من غير مستهلك | بيبقى `Dispatched` لصفر مستهلكين | تسجيل مستهلك بعدين ما يعيدش أحداث قبل وجوده؛ الجدول ما يكبرش بأحداث مستنية مستهلك مش موجود |

## حدود الضمان (مقصودة وموثقة)
- الحدث لازم يترفع على Aggregate متتبَّع في نفس السياق اللي بيحفظ؛ `ExecuteUpdate`/`ExecuteDelete` ما بترفعش أحداث.
- سياق ما بيربطش جدول الـ Outbox (مش `ModuleDbContext` ومش بينده `ApplyDomainEventOutbox`) بيترفض بصوت عالي وقت الحفظ، بدل تسليم صامت غير موثوق.
- مستهلك بيكتب بره الداتابيز (HTTP/ملف) لسه ممكن يتكرر عند إعادة التسليم؛ الـ Idempotency عنده مسؤوليته (مفتاح عند الطرف التاني).
- الـ Migration لازم تتطبق قبل/مع الكود الجديد: من غير الجدول، أي حفظ بيرفع حدث هيفشل بصوت عالي. الرجوع بالكود بس آمن بعد وجود الجدول؛ حذف الجدول محتاج الكود القديم، وصفوف Pending بتضيع مع الحذف.

## بدائل مرفوضة
- **جدول Outbox لكل موديول:** حدود أنضف نظريًا، بس 10 جداول وDispatcher بيجمع من 10 أماكن وترتيب عالمي أصعب، من غير أي مكسب ذرية (الذرية من السياق مش الـ Schema).
- **النشر من الذاكرة + إعادة محاولة في نفس الـ process:** الكراش لسه بيضيّع الحدث؛ دي المشكلة أصلًا.
- **إعادة استخدام Integration Outbox:** بيحفظ من سياق `platform` الخاص فهو dual-write غير ذري مع شغل الموديول، وعقده لأنظمة خارجية (target/payload خام) مش لمستهلكين داخليين بأنواع أحداث.
- **Exactly-Once:** غير قابل للتحقيق مع آثار جانبية خارج الترانزاكشن؛ At-Least-Once + Idempotency هو العقد الصريح.

## التنفيذ والتحقق
- Migration `AddDomainEventOutbox` على `PlatformSettingsDbContext` بس (الـ 9 سياقات التانية: لا تغييرات معلّقة، لأن الربط عندهم `ExcludeFromMigrations`)، اتولدت بـ `scripts/docker-migrations-add.ps1` واتتحقق منها على داتابيز مؤقتة بـ `scripts/docker-migrations.ps1`.
- تيستس PostgreSQL حقيقية (`DomainEventOutboxTests`): حفظ ذري، Rollback من غير صف، Ambient Joining Commit/Rollback، تسليم بعد الـ Commit، Retry ثم نجاح من غير إعادة الناجحين، `Dead` بعد الحد، حدث محفوظ يسلّمه Dispatcher اشتغل بعده (محاكاة كراش)، نوع غير معروف يموت من غير ما يوقف غيره، وhelper الـ Idempotency ذري مع شغل المستهلك.
- التوثيق: `docs/ArchitectureDesigns/03-persistence-and-events.md`.
