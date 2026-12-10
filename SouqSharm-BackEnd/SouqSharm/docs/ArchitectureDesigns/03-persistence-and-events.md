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
    Ctx->>DB: COMMIT
    Ctx->>DE: SavedChanges
    DE->>H: dispatch events, then clear
```

| Interceptor | بيعمل إيه | شرطه على الـ Entity |
|---|---|---|
| `SoftDeleteInterceptor` | الـ Delete بيتحول لـ Update: `IsDeleted = true` و `DeletedAtUtc = now` | `ISoftDeletable` بـ properties ليها setter (ممكن يكون private) |
| `AuditableInterceptor` | في الإضافة بيملا `CreatedAtUtc` و `CreatedBy`، وفي التعديل `ModifiedAtUtc` و `ModifiedBy`، وبيمنع تغيير الـ Created* | `IAuditable` بنفس الشرط |
| `DomainEventsInterceptor` | بعد الـ Commit: يجمع الأحداث، ويمسحها، وينشرها | `AggregateRoot<TId>` |

- الوقت جاي من `IClock` (فوق `TimeProvider`، ومسجل مرة واحدة)، والمستخدم من `ICurrentUser` لو متسجل.
- **`SaveChanges` العادية (sync) مرفوضة** لو فيه أحداث مستنية، لأن الـ handlers async.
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
| `DomainEventDispatcher` (in-process، بيحل الـ handlers من DI، والـ reflection بيتحفظ cache) | SharedKernel.Infrastructure/Events |
| تسجيل الـ handlers تلقائياً بمسح Assembly الموديول | SharedKernel.Infrastructure/Messaging (`AddHandlersFromAssembly`) |

أي `IDomainEventHandler<TEvent>` يتحط في Application assembly بتاع موديول بيتسجل تلقائياً (Scoped، مع Logging decorator) من نفس سطر `AddHandlersFromAssembly` اللي بيسجل الـ Command/Query handlers؛ مفيش تسجيل يدوي. الحدث الواحد ممكن يكون ليه أكتر من handler، وبيتنفذوا بالترتيب حسب اسم الـ implementation عشان الترتيب يبقى ثابت. الـ handler بيتلقط لنوع الحدث المطابق بالظبط، مش لأنواع وارثة منه.

### حالة التواصل والإيفنتس (مصفوفة صريحة)

| القطعة | الحالة | ملحوظة |
|---|---|---|
| Command/Query handlers اليدوية (من غير MediatR، ADR-0005) | ✅ شغالة | حقن مباشر في الـ endpoints، وLogging decorator |
| التواصل بين الموديولز | ✅ شغال | نداءات مباشرة متزامنة عن طريق Contracts interfaces، مش عن طريق إيفنتس |
| تسجيل `IDomainEventHandler<T>` | ✅ شغال | اكتشاف تلقائي من Application assembly لكل موديول، ويسمح بأكتر من handler للحدث |
| مستهلكو الـ Domain Events في البيزنس | ⏳ لسه صفر | الأحداث موجودة وبتترفع، لكن مفيش handler بيزنس بيستهلكها لحد دلوقتي؛ الإشعارات الحالية نداءات صريحة ومتغيرتش |
| تسليم الـ Domain Events | ⚠️ غير موثوق | بيتنشر من الذاكرة بعد الـ Commit؛ لو الـ process وقع أو الـ handler فشل، الحدث بيضيع. لا يصلح لآثار جانبية حرجة (فلوس، مخزون، إشعارات لازم توصل) |
| Notification Outbox (إيميل/In-App) | ✅ شغال | محفوظ في الداتابيز، إعادة محاولة، وحالات نهائية؛ ده مسار التسليم الموثوق الحالي للإشعارات |
| Integration Inbox/Outbox للأنظمة الخارجية | ⏳ أساس غير مستخدم | مفيش Sender/Handler مسجل في v1 |

**الضمان الحالي:** الأحداث بتتنشر **بعد** الـ Commit. لو الـ handler فشل، البيانات بتكون اتحفظت والحدث بيضيع، والاستثناء بيطلع للـ request رغم إن الحفظ نجح.
**الخطوة الجاية الصح قبل الاعتماد على الإيفنتس:** Outbox محفوظ في نفس الـ Transaction (S10)، والحدث يتنشر من Background Worker مع إعادة محاولة وIdempotency عند المستهلك. لحد ما ده يتعمل، أي أثر جانبي لازم يوصّل يفضل نداء صريح أو يعدي على Notification Outbox، مش Domain Event.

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

الـ `DbContext` بتاع الموديول بيطبق `IUnitOfWork` مباشرة (مفيش كلاس إضافي). كل موديول بيعمل Interface خاص بيه (`IIdentityUnitOfWork : IUnitOfWork`) عشان الـ Handler ميستلمش UoW موديول تاني. الأفكار مأخوذة من `IUnitOfWork` و `TransactionBehavior` في NexusCore، بس من غير Behavior (مفيش MediatR):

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
        U->>U: Post-commit actions + Domain events
    else Result فاشل أو Exception
        S->>DB: ROLLBACK
        U->>U: ChangeTracker.Clear، ومفيش أي Side effects
    end
```

القواعد:
- **Nested:** نداء جوه نداء بيدخل في نفس الـ Transaction، وممنوع يرفع الـ Isolation (Exception).
- **الـ Retry:** الـ Transaction كلها بتتنفذ جوه الـ Execution strategy، فلو حصل خطأ مؤقت أو 40001/40P01 العملية كلها بتتعاد من الأول، والتعارض في الـ Row version بيتعاد من الـ Loop بتاع `ExecuteInTransactionAsync` (محدود بـ `Persistence:MaxRetries`). لذلك الـ op لازم يقرا اللي هيعدله جواه.
- **الأحداث:** `DomainEventsInterceptor` بيبعت الأحداث فوراً بعد Save عادي، أما جوه Transaction فبيحطها Post-commit (عمرها ما بتتبعت لو حصل Rollback).

## الـ Repositories

`IRepository<TAggregate, TId>` في الـ SharedKernel (GetById / Add / Remove بس)، و `EfRepository<TContext, TAggregate, TId>` في الـ Infrastructure. متاخدة من `IGenericRepository` في NexusCore مع تعديلين: **للـ Aggregates بس**، و **مفيش `IQueryable` طالع برا**. كل Aggregate ليه Interface خاص بيه في الـ Application (مثلاً `IStoreRepository`) فيه الدوال اللي محتاجها بس، والتطبيق بيعمل Override لـ `QueryForLoad` عشان يحمّل الأبناء. القراءات الخاصة بالشاشات بتروح للـ Query handlers (AsNoTracking)، مش للـ Repository.

## التسمية والأنواع المشتركة

- **snake_case** لكل الجداول والأعمدة (EFCore.NamingConventions)، والـ Filters المكتوبة SQL لازم تبقى snake_case.
- `Currency` ← كود ISO (3 حروف)، و `LocalizedText` ← `jsonb`، و decimal ← (18,4). ده متسجل في `ModuleDbContext.ConfigureConventions` لكل الموديولز.
