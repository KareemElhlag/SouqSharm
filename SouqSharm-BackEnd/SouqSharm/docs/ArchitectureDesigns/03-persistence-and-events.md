# 03 — Persistence & Domain Events

> **الكود:** `src/SharedKernel/SouqSharm.SharedKernel.Infrastructure/` · **الاختبارات:** `tests/SouqSharm.SharedKernel.Infrastructure.Tests/` (SQLite)

## المبدأ

**PostgreSQL** ([ADR-0004](../build/adr/0004-postgresql.md)): قاعدة بيانات واحدة، و **Schema لكل موديول**. كل موديول ليه `DbContext` بيورث من `ModuleDbContext`. السلوك المشترك (التدقيق، والحذف المنطقي، ونشر الأحداث، والـ Health) **مش بيتكتب في كل موديول**، لكنه بيتضاف بسطر واحد.

```csharp
// DbContext الموديول
internal sealed class MarketplaceDbContext(DbContextOptions<MarketplaceDbContext> options)
    : ModuleDbContext(options), IMarketplaceUnitOfWork
{
    protected override string Schema => "marketplace";
    public DbSet<Product> Products => Set<Product>();
    // الإعدادات في IEntityTypeConfiguration جوه نفس الـ Assembly، وبتتلقط تلقائياً
}

// في IModule.AddServices
services.AddModuleDbContext<MarketplaceDbContext>(configuration, schema: "marketplace");
```

| `ModuleDbContext` بيعمل | |
|---|---|
| `HasDefaultSchema(Schema)` | كل جداول الموديول في الـ Schema بتاعه |
| `ApplyConfigurationsFromAssembly` | يلقط كل `IEntityTypeConfiguration` في الموديول |
| `ApplySoftDeleteQueryFilters()` | آخر خطوة، بعد كل الإعدادات |
| `decimal` → `numeric(18,4)` | من غير ما الأرقام تتقرب في صمت |
| `IUnitOfWork` | `SaveChangesAsync` |

| `AddModuleDbContext` بيعمل | |
|---|---|
| `UseNpgsql` + جدول الـ Migrations جوه الـ Schema | |
| `EnableRetryOnFailure` | الـ Transaction اليدوي لازم يتلف في `CreateExecutionStrategy()` |
| `AddSharedKernelInterceptors` | بالترتيب الإلزامي |
| Health check `db-<schema>` عليه tag `ready` | بيظهر في `/health/ready` |

**كل موديول بيعرّف واجهة UoW خاصة بيه** (`IMarketplaceUnitOfWork : IUnitOfWork`)، عشان الـ Handlers متاخدش `IUnitOfWork` بتاع موديول تاني بالغلط.

### التطوير المحلي

```bash
docker compose up -d        # PostgreSQL 18 على localhost:5433 (souqsharm / souqsharm_dev)
```
الـ Connection string للتطوير في `appsettings.Development.json`. في الإنتاج: `ConnectionStrings__SouqSharm` من Environment / Secret store.

## الـ Interceptors (الترتيب إلزامي)

```mermaid
sequenceDiagram
    participant App as Use case
    participant Ctx as DbContext
    participant SD as SoftDeleteInterceptor
    participant AU as AuditableInterceptor
    participant DB as Database
    participant DE as DomainEventsInterceptor
    participant H as Event handlers

    App->>Ctx: SaveChangesAsync()
    Ctx->>SD: Deleted ISoftDeletable → Modified + IsDeleted
    Ctx->>AU: Created*/Modified* + user
    Ctx->>DE: SavingChanges: raised events become outbox rows on the same context
    Ctx->>DB: COMMIT (work + outbox rows together)
    Note over DB,H: later, DomainEventOutboxWorker claims rows (SKIP LOCKED) and delivers to handlers
```

| Interceptor | بيعمل إيه | شرطه على الـ Entity |
|---|---|---|
| `SoftDeleteInterceptor` | الـ Delete بيتحول لـ Update: `IsDeleted = true` و `DeletedAtUtc = now` | `ISoftDeletable` بـ properties ليها setter (ممكن يكون private) |
| `AuditableInterceptor` | في الإضافة بيملا `CreatedAtUtc` و `CreatedBy`، وفي التعديل `ModifiedAtUtc` و `ModifiedBy`، وبيمنع تغيير الـ Created* | `IAuditable` بنفس الشرط |
| `DomainEventsInterceptor` | قبل الحفظ: كل حدث مترفع بيبقى صف `platform.domain_event_outbox` على نفس السياق (ذري مع الشغل)، والأحداث بتتمسح من الـ Aggregate بعد نجاح الحفظ؛ التسليم بعد الـ Commit من الـ Worker | `AggregateRoot<TId>` |

- الوقت جاي من `IClock` (فوق `TimeProvider`، ومسجل مرة واحدة)، والمستخدم من `ICurrentUser` لو متسجل.
- **`SaveChanges` العادية (sync) مسموحة** مع الأحداث: حفظ صف الـ Outbox مش محتاج handler async، والتسليم بيحصل بعدين من الـ Worker.
- **DbContext pooling مش مدعوم**، لأن الـ interceptors بتعيش جوه الـ scope.

## الحذف المنطقي

- `ApplySoftDeleteQueryFilters()` بيضيف `WHERE IsDeleted = 0` لكل Entity جذر بيطبق `ISoftDeletable`.
- الإدارة أو التدقيق ممكن يقروا المحذوف عن طريق `IgnoreQueryFilters()`.
- **لسه مش مدعوم:** الحذف المتسلسل للأبناء. كل موديول بيحدد سلوكه لحد ما نتفق على قاعدة عامة.

## الـ Domain Events

| القطعة | المكان |
|---|---|
| `IDomainEvent` / `DomainEvent` / `AggregateRoot.Raise` | SharedKernel/Domain |
| `IDomainEventDispatcher` / `IDomainEventHandler<T>` | SharedKernel/Abstractions |
| `DomainEventDispatcher` (in-process فوري، مش مسار التسليم الموثوق) | SharedKernel.Infrastructure/Events |
| `DomainEventOutboxDispatcher` + `DomainEventOutboxWorker` (تسليم موثوق بعد الـ Commit) | SharedKernel.Infrastructure/Events + Hosting/Platform |
| `IDomainEventIdempotency` (helper المستهلك الآمن عند التكرار) | SharedKernel/Abstractions |
| تسجيل الـ handlers تلقائياً بمسح Assembly الموديول | SharedKernel.Infrastructure/Messaging (`AddHandlersFromAssembly`) |

أي `IDomainEventHandler<TEvent>` يتحط في Application assembly بتاع موديول بيتسجل تلقائياً (Scoped، مع Logging decorator) من نفس سطر `AddHandlersFromAssembly` اللي بيسجل الـ Command/Query handlers؛ مفيش تسجيل يدوي. الحدث الواحد ممكن يكون ليه أكتر من handler، وبيتنفذوا بالترتيب حسب اسم الـ implementation عشان الترتيب يبقى ثابت. الـ handler بيتلقط لنوع الحدث المطابق بالظبط، مش لأنواع وارثة منه.

### حالة التواصل والإيفنتس (مصفوفة صريحة)

| القطعة | الحالة | ملحوظة |
|---|---|---|
| Command/Query handlers اليدوية (من غير MediatR، ADR-0005) | ✅ شغالة | حقن مباشر في الـ endpoints، وLogging وValidation decorators، وTransaction behavior اختياري بـ `ITransactionalCommand` |
| التواصل بين الموديولز | ✅ شغال | نداءات مباشرة متزامنة عن طريق Contracts interfaces، مش عن طريق إيفنتس |
| تسجيل `IDomainEventHandler<T>` | ✅ شغال | اكتشاف تلقائي من Application assembly لكل موديول، ويسمح بأكتر من handler للحدث |
| مستهلكو الـ Domain Events في البيزنس | ✅ 17 مستهلك إشعارات (ADR-0014) | كل إشعار بيزنس موجود بقى مستهلك في Application بتاع موديوله؛ 29 إيفنت من غير سلوك إشعار فضلوا صامتين، وأكواد OTP فضلت صريحة |
| تسليم الـ Domain Events | ✅ موثوق (Transactional Outbox، ADR-0013) | الحدث بيتحفظ في نفس ترانزاكشن الشغل وبيتسلم بعد الـ Commit بـ Worker مع Retry/Backoff وDead وSKIP LOCKED؛ التسليم At-Least-Once والمستهلك لازم يكون Idempotent |
| Notification Outbox (إيميل/In-App) | ✅ شغال | محفوظ في الداتابيز، إعادة محاولة، وحالات نهائية؛ ده مسار التسليم الموثوق الحالي للإشعارات |
| Integration Inbox/Outbox للأنظمة الخارجية | ⏳ أساس غير مستخدم | مفيش Sender/Handler مسجل في v1 |

**الضمان الحالي (ADR-0013):** الحدث بيتحفظ ذريًا مع الشغل اللي أنتجه في `platform.domain_event_outbox` (مربوط في كل `ModuleDbContext` ومملوك لـ `PlatformSettingsDbContext`، نفس نمط جدول الـ Audit، فمفيش dual-write حتى مع Ambient Transaction)، والـ Worker بيسلّمه بعد الـ Commit للمستهلكين المسجلين. كراش بعد الـ Commit ما بيضيّعش الحدث، وفشل مستهلك ما بيوقّعش الـ request الأصلي: بيتسجل ويتعاد بتراجع أسي (5 ثواني تتضاعف لحد 5 دقائق) ويبقى `Dead` بعد 10 محاولات. التسليم **At-Least-Once** مش Exactly-Once: الـ Dispatcher بيتخطى مستهلك سجّل نجاحه في `platform.domain_event_processed`، والمستهلك اللي بيكتب في الداتابيز يستخدم `IDomainEventIdempotency` عشان يسجّل نفسه في نفس حفظ شغله. الترتيب FIFO حسب وقت الحفظ بقدر الإمكان، والـ Retries/التوازي ممكن يعيدوا الترتيب. حدث من غير مستهلك مسجل بيبقى `Dispatched` لصفر مستهلكين (تسجيل مستهلك بعدين ما يعيدش اللي فات)، ونوع حدث غير معروف/تالف بيعيد المحاولة ويبقى `Dead` من غير ما يوقّع الـ Worker. ومن ADR-0014 الإشعارات دي بقت مستهلكين للإيفنتس: `NotifyOnceAsync` بيحفظ الإشعار وصف `domain_event_processed` في SaveChanges واحد من سياق NotificationCenter (بينضم لترانزاكشن الـ Dispatcher)، فإعادة التسليم ما تعملش إشعار مكرر، والنداءات الصريحة اتشالت من الـ Command Handlers. أكواد OTP فضلت صريحة بعد الـ Commit.

## الـ Paging

```csharp
var sort = new SortMap<Product>()
    .Add("name", p => p.Name)
    .Add("price", p => p.Price.Amount)
    .WithDefault("name");

var sorted = sort.Apply(db.Products, request.Sort);           // SK.Sort.UnknownField لو الحقل مش مسموح
if (sorted.IsFailure)
    return sorted.Error.ToProblem();

var page = await sorted.Value.ToPagedListAsync(request.Page, ct);
```
(الشكل النهائي لاستخدامه في الـ Endpoints بيتوثق في [SoftwareDesigns/03](../SoftwareDesigns/03-api-building-blocks.md).)

- `PageRequest` بيعدّل أي قيمة غلط: الصفحة ≥ 1، والحجم من 1 لـ 100.
- `ToPagedListAsync` بينفذ COUNT واستعلام صفحة واحدة.

## `IUnitOfWork` والـ Transactions

الـ `DbContext` بتاع الموديول بيطبق `IUnitOfWork` مباشرة (مفيش كلاس إضافي). كل موديول بيعمل Interface خاص بيه (`IIdentityUnitOfWork : IUnitOfWork`) عشان الـ Handler ميستلمش UoW موديول تاني. الأفكار مأخوذة من `IUnitOfWork` و `TransactionBehavior` في NexusCore، والـ Behavior نفسه موجود عندنا كـ Decorator يدوي (مفيش MediatR، ADR-0005) — تفاصيله تحت الجدول:

| العضو | الاستخدام |
|---|---|
| `SaveChangesAsync` | الحالة العادية: Save واحد هو أصلاً Atomic (وعليه Row version: نسخة قديمة ← `ConcurrencyConflictException`) |
| `ExecuteInTransactionAsync(op, options)` | أكتر من Save مع بعض، أو Retry تلقائي للتعارض، أو مع الـ Locks. `TransactionOptions`: Isolation، `MaxRetries`، `RetryOnConflict`، `ConflictError`، `RollbackOnFailure` |
| `EnqueuePostCommitAction` | حاجة جانبية (إيميل، Cache) تتنفذ بعد الـ Commit بس، مرة واحدة حتى لو حصل Retry |
| `LockForUpdateAsync(entity)` | Row lock (`FOR UPDATE`) + إعادة قراءة، Timeout 2 ث ← `GEN.Busy` |
| `AcquireAdvisoryLockAsync(key)` | قفل بمفتاح نصي لحد آخر الـ Transaction |
| `ReloadAsync(entity)` | قراءة القيم الحالية (أول خطوة في محاولة متعادة) |

**التزامن:** كل Aggregate عليه `Version` ← `xmin` من Convention واحدة، والموديولز مبتعملش `catch` لأي استثناء تزامن أو Unique. إمتى تستخدم أنهي أداة: [build/12](../build/12-concurrency-and-transactions.md).

```mermaid
sequenceDiagram
    participant H as Handler
    participant U as ModuleDbContext
    participant S as ExecutionStrategy (Npgsql retry)
    participant DB as PostgreSQL
    H->>U: ExecuteInTransactionAsync(op, isolation)
    U->>S: ExecuteAsync
    S->>DB: BEGIN (isolation)
    S->>H: op(ct) — Saves، و Events بتتأجل
    alt Result ناجح
        S->>DB: COMMIT
        U->>U: Post-commit actions; domain events already stored in the outbox
    else Result فاشل أو Exception
        S->>DB: ROLLBACK
        U->>U: ChangeTracker.Clear، ومفيش أي Side effects
    end
```

القواعد:
- **Nested:** نداء جوه نداء بيدخل في نفس الـ Transaction، وممنوع يرفع الـ Isolation (Exception).
- **الـ Retry:** الـ Transaction كلها بتتنفذ جوه الـ Execution strategy، فلو حصل خطأ مؤقت أو 40001/40P01 العملية كلها بتتعاد من الأول، والتعارض في الـ Row version بيتعاد من الـ Loop بتاع `ExecuteInTransactionAsync` (محدود بـ `Persistence:MaxRetries`). لذلك الـ op لازم يقرا اللي هيعدله جواه.
- **الأحداث:** `DomainEventsInterceptor` بيبعت الأحداث فوراً بعد Save عادي، أما جوه Transaction فبيحطها Post-commit (عمرها ما بتتبعت لو حصل Rollback).

### الـ Transaction behavior (Pipeline)

ترتيب الـ Pipeline للـ Command handlers: **`Logging(Validation(Transaction(handler)))`** للكوماند المعلّم، و`Logging(Validation(handler))` لغير المعلّم. الـ Query handlers عليها `Logging(Validation(handler))` وعمرها ما بتفتح Transaction، والـ Domain Event handlers عليها Logging بس.

الاستخدام اختياري وصريح: الكوماند بيطبّق `ITransactionalCommand` (في `SharedKernel/Messaging`)، و`AddHandlersFromAssembly` بيكتشف واجهة الـ UoW الوحيدة المعلنة في Application assembly بتاع الموديول (مثلًا `IStoresUnitOfWork`) وبيشغّل الـ Handler كله جوه `ExecuteInTransactionAsync` عليها. لو الـ Assembly مفيهوش واجهة UoW واحدة بالظبط، المشروع بيقع عند بدء التشغيل بدل ما يشتغل من غير Transaction في صمت.

- **النجاح بس بيـ Commit**: `Result` ناجح ← Commit، و`Result` فاشل أو Exception ← Rollback لكل اللي اتحفظ في الـ Handler، بما فيه سياقات بتنضم للـ Ambient Transaction زي الإشعارات. كتابة موديول تاني مش بينضم للـ Ambient بتفضل مستقلة، فالذرية حدودها الموديول صاحب الكوماند + المنضمين بس.
- **مفيش Replay**: الـ Behavior بيستخدم `MaxRetries = 0`، لأن إعادة تشغيل Handler كامل مش آمنة إلا لو اتكتب لكده. التعارض بيرجع `Result` فاشل (`GEN.Conflict`) بدل ما الـ Handler يتعاد.
- **Nested**: نداء `ExecuteInTransactionAsync` صريح جوه Handler معلّم بيدخل في نفس الـ Transaction وخياراته بتتجاهل. لذلك الكوماندات اللي محتاجة Retry أو Locks أو Isolation أعلى أو Commit رغم الفشل (`RollbackOnFailure = false`، زي عدّ محاولات OTP الغلط) **مبتتعلّمش**، وبتفضل تدير ترانزاكشنها صراحة.
- **علّم بس اللي آمن**: Handler قصير، بيقرا اللي هيعدله، ومفيهوش شغل بطيء جوه الترانزاكشن (Hashing، HTTP، تخزين ملفات) ولا أثر جانبي لازم يعيش رغم الفشل. Save واحد أصلًا Atomic، فالـ Behavior قيمته الحقيقية في أكتر من Save أو حفظ + إشعار لازم ينجحوا أو يتراجعوا مع بعض.

**التطبيق الحالي (9 من 100 كوماند):** كوماندات الكارت في Commerce (`AddToCart`، `ChangeCartLine`، `RemoveCartLine`) وإعدادات المتجر في Stores (`ChangeStoreCategory`، `ChangeStoreCurrency`، `SetStoreDirectContact`، `SetStoreLocation`، `SetMyStoreLocation`، `SetStoreAddressVisibility`).

**تصنيف الـ91 الباقيين (مراجعة كاملة 2026-12-10، صفر مرشح إضافي آمن للتعليم):**

| التصنيف | العدد | ليه مش معلّم |
|---|---:|---|
| ترانزاكشن صريحة خاصة | 36 | الـHandler بيدير `ExecuteInTransactionAsync` بخيارات مقصودة (Retry عند التعارض، قفل، عزل، تعويض عبر موديولز)؛ التعليم يجعلها متداخلة فتُتجاهل الخيارات ويضيع الـRetry |
| حفظ واحد ذري | 36 | `SaveChanges` واحد (أو `ExecuteUpdate` واحد) ذري بذاته؛ التعليم لا يضيف شيئًا، وقد يقدّم خطوات ما بعد الحفظ (مسح كاش، Audit، Release ملف) إلى ما قبل الـCommit |
| شغل بطيء/خارجي | 13 | Hashing (PBKDF2) أو Captcha أو رفع/Claim/Release ملفات أو قراءة مصدر خارجي؛ التعليم يحبس الترانزاكشن أثناءه أو ينقل خطوة ما بعد الـCommit لداخله |
| Commit رغم الفشل | 6 | كتابة لازم تعيش بعد فشل الـResult: عدّ محاولات OTP (`ConfirmEmail`، `ResetPassword`)، عدّ Lockout (`Login`، `ChangePassword`)، إلغاء جلسة عند إعادة استخدام Refresh Token (`RefreshTokens`)، وإعادة تسعير السلة (`Checkout`)؛ التعليم يعمل لها Rollback |

القاعدة للمستقبل: الكوماند الجديد يُعلَّم فقط لو كتاباته متعددة وكلها في موديوله (أو موديولز بتنضم Ambient) ومفيش شغل بطيء/خارجي ولا كتابة لازم تعيش بعد الفشل ولا ترانزاكشن صريحة بخيارات مقصودة؛ غير كده يتصنف في الجدول ده. التعميم بعد كده بيتم كوماند كوماند بمراجعة: هل فيه أكتر من كتابة؟ هل فيه أثر جانبي أو شغل بطيء؟ هل الفشل لازم يتراجع ولا يتسجل؟ وبعدين تعليم الكوماند وتيست على مستوى الموديول.


### الـ Behaviors كلها (Pipeline الـ Handlers)

| Behavior | الحالة | مكانه وليه |
|---|---|---|
| Logging | ✅ كل الـ Handlers | بره خالص عشان يسجل نتيجة الـ Validation والـ Transaction كمان؛ الاسم والنتيجة والمدة بس، من غير Payload |
| Validation | ✅ Commands وQueries اللي ليها Validator مسجل | قبل الـ Transaction عشان الطلب غير الصالح ما يفتحش Transaction ولا يوصل للـ Handler، سواء جاي من MVC أو Job أو موديول تاني |
| Transaction | ✅ اختياري بـ `ITransactionalCommand` | جوه الـ Validation؛ التفاصيل والتصنيف تحت |
| Authorization | ✅ بره الـ Pipeline عمدًا | Policies و`[RequirePermission]` على الـ Endpoint وStaff permission بتتقرأ Live؛ الـ Handler بيستلم Actor IDs وبيتحقق من ملكية/حالة البيزنس بنفسه، فـ Behavior عام كان هيكرر قرار الـ Endpoint من غير سياق HTTP |
| Caching | ✅ بره الـ Pipeline عمدًا | مفيش HybridCache عام؛ الكاش الحالي متخصص (`CachedSessionValidator` و`CachedStaffPermissionReader` بـ `IMemoryCache`). كاش Query عام محتاج مفاتيح وإبطال لكل Query، فبيتعمل جوه الـ Query handler عند الحاجة مش Decorator أعمى |
| Performance | ✅ قياس موجود، مش Behavior منفصل | الـ Logging decorator بيقيس مدة كل Handler، وOpenTelemetry traces/metrics وRate limiting على مستوى الـ Host؛ Behavior أداء تاني كان هيبقى قياس مكرر |

**Validation بالتفصيل:** الـ SharedKernel بيعرّف `IMessageValidator<TMessage>` بس، من غير مرجع FluentValidation (ممنوع معماريًا هناك). الـ Adapter في `Api.Shared` (`FluentMessageValidator<T>` + `AddMessageValidator<TMessage, TValidator>()`) بيحوّل أخطاء FluentValidation لنفس `ValidationError` وأكواد الكتالوج، وبيحتفظ بباراميترات الرسالة (`{max}`، `{permission}`، `{code}`، `{from}`/`{to}`) عشان النص المترجم يطلع كامل. فلتر MVC بيعدّي الـ Command/Query messages عمدًا عشان القواعد ما تتنفذش مرتين، وبيفضل يتحقق من DTOs غير الرسائل. أي Validator جديد لرسالة بيتسجل بسطر `AddMessageValidator` واحد في Module بتاعه، وبيشتغل في الـ Pipeline على طول.

**التغطية (2026-12-10):** الرسائل كلها 155 (100 Command + 55 Query). الـ Validators المسجلة كانت 6 (Identity: التسجيل فردي/تاجر، Login، Forgot/Reset/Change Password) وبقت **84** بعد إضافة 78 Validator جديد (Identity ‏+7، Stores ‏21، Listings ‏19، Commerce ‏4، Reviews ‏5، Bookables ‏21، Storage ‏1). القاعدة: الـ Validator بيتحقق من **شكل** المدخلات بس — اللي الـ Handler/الدومين بيرفضه أصلًا من غير ما يحتاج داتابيز أو سياق: أطوال وحدود الدومين، قيم مطلوبة، صيغ (slug، عملة، لغة مدعومة، HH:mm)، نطاقات رقمية، enums وflags، ونصوص مترجمة (لغة مدعومة + نص حقيقي واحد على الأقل + حد الطول). وبنفس أكواد الكتالوج اللي الـ Handler كان بيرجعها، فالعقد الخارجي ما اتغيرش؛ اللي اتغير إن الرفض بيحصل قبل فتح Transaction وقبل الـ Handler. اللي محتاج داتابيز/سياق يفضل عند الـ Handler/الدومين: الوجود والملكية والحالة والانتقالات، التداخل والسعة والجداول، الفئة النشطة ونوعها، اكتمال الترجمة للغات المطلوبة، `DetailsJson` حسب النوع واللغة، توفر المخزون، وحجم/نوع الملف الحقيقي من الـ stream.

**الـ 71 رسالة اللي من غير Validator — تصنيف مقصود مش نقص:**

| التصنيف | العدد | الرسائل وليه |
|---|---:|---|
| مدخلات موثوقة: Guid من الـ Route/Auth/الفاعل أو bool بس | 47 | Identity: `GetUserAccountQuery`، `ReactivateUserCommand`، `EndSessionCommand`، `EndAllSessionsCommand`، `GetMeQuery`، `ListMySessionsQuery`، `ReactivateStaffCommand`، `ListStaffQuery`، `GetStaffMeQuery` — Stores: `LinkStoreOwnerCommand`، `UnlinkStoreOwnerCommand`، `TransferStoreOwnerCommand`، `ActivateStoreCommand`، `SetStore360MediaCommand`، `GetStoreQuery`، `GetMyStoreQuery`، `ApproveStoreMediaCommand`، `RemoveStoreMediaCommand`، `GetPublicStoreQuery`، `ChangeStoreCategoryCommand`، `SetStoreAddressVisibilityCommand` — Listings: `GetPublicProductQuery`، `ListProductCategoriesQuery`، `CancelOfferCommand`، `ApproveOfferCommand`، `RemoveVariantCommand`، `RemoveExtraCommand`، `ArchiveProductCommand`، `UnarchiveProductCommand`، `GetProductQuery`، `GetMyProductQuery` — Commerce: `RemoveCartLineCommand`، `GetCartQuery`، `GetOrderQuery`، `GetMyOrderQuery`، `GetStoreOrderQuery` — Reviews: `ListMyStoreReviewsQuery` — Bookables: `GetMyBookingQuery`، `GetStoreBookingQuery`، `GetBookingQuery`، `GetBookableQuery` — SharedServices: `ListMyUploadsQuery`، `DeleteMyUploadCommand` و4 رسائل NotificationCenter. الـ Guid الفاضي بياخد نفس معاملة «غير موجود» عند الـ Handler؛ تحويله لخطأ Validation كان هيغيّر العقد من غير مكسب |
| من غير مدخلات أصلًا | 1 | `ListStoreCategoriesQuery` |
| فلاتر بتتطبّع/تتتجاهل عمدًا عند الـ Handler أو الـ Infrastructure | 16 | الصفحات بتتظبط (`PageRequest` بيقفل الصفحة ≥1 والحجم 1..100، و`StoreReviewQueueQuery` بيقفل `Take`) والبحث بيتنضف ويتقص عند 100 حرف، فرفضها كان هيكسر سلوك مقصود: `ListMerchantsQuery`، `StoreReviewQueueQuery`، `ListPublicStoresQuery`، `BrowseProductsQuery`، `ListMyOffersQuery`، `ListPendingOffersQuery`، `ListActiveOffersQuery`، `ListStockMovementsQuery`، `ListMyProductsQuery`، `ListPendingProductsQuery`، `ListMyOrdersQuery`، `ListStoreOrdersQuery`، `ListOrdersQuery`، `ListMyBookingsQuery`، `ListStoreBookingsQuery`، `ListBookingsQuery`. والحالة/النوع/الفرز غير المعروف في قوايم الطلبات والحجوزات والمنتجات بيتم تجاهله أو يرجع للافتراضي في الـ Infrastructure، فمفيش رفض ننقله للـ Validator. |
| تدفقات أمان بخطأ موحّد | 4 | `SendEmailVerificationCommand` و`ConfirmEmailCommand` (OTP: عدّ المحاولات وCommit رغم الفشل وأولوية «اتأكد قبل كده»)، `RefreshTokensCommand` (خطأ موحّد ما يسرّبش أنهي جزء غلط)، `OpenObjectQuery` (رابط موقّع، `LinkInvalid` موحّد) |
| Jobs داخلية | 2 | `ExpireStaleBookingsCommand` (من غير مدخلات)، `ExpireStaleOrdersCommand` (مدخل Job داخلي) |
| حذف بمفتاح بمعاملة «غير موجود» | 1 | `RemoveProductMediaCommand` — المفتاح غير الموجود بيرجع «غير موجود» عند الـ Handler. (`RemoveBookableMediaCommand` ليه Validator للنوع، والمفتاح بنفس المعاملة) |

مجموع الصفوف 71 = 155 − 84، وكل رسالة محسوبة مرة واحدة.

## الـ Repositories

`IRepository<TAggregate, TId>` في الـ SharedKernel (GetById / Add / Remove بس)، و `EfRepository<TContext, TAggregate, TId>` في الـ Infrastructure. متاخدة من `IGenericRepository` في NexusCore مع تعديلين: **للـ Aggregates بس**، و **مفيش `IQueryable` طالع برا**. كل Aggregate ليه Interface خاص بيه في الـ Application (مثلاً `IStoreRepository`) فيه الدوال اللي محتاجها بس، والتطبيق بيعمل Override لـ `QueryForLoad` عشان يحمّل الأبناء. القراءات الخاصة بالشاشات بتروح للـ Query handlers (AsNoTracking)، مش للـ Repository.

## التسمية والأنواع المشتركة

- **snake_case** لكل الجداول والأعمدة (EFCore.NamingConventions)، والـ Filters المكتوبة SQL لازم تبقى snake_case.
- `Currency` ← كود ISO (3 حروف)، و `LocalizedText` ← `jsonb`، و decimal ← (18,4). ده متسجل في `ModuleDbContext.ConfigureConventions` لكل الموديولز.
