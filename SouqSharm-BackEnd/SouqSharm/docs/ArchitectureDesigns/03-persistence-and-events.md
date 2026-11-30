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

**الضمان الحالي:** الأحداث بتتنشر **بعد** الـ Commit. لو الـ handler فشل، البيانات بتكون اتحفظت والحدث بيضيع. ده مقبول للإشعارات وما شابهها في الـ MVP.
**القادم:** Outbox (S10)، والحدث يتحفظ في نفس الـ Transaction ويتنشر من Background Worker. الـ Interceptor اتصمم عشان يتبدل بده من غير ما الموديولز تتغير.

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
| `SaveChangesAsync` | الحالة العادية: Save واحد هو أصلاً Atomic |
| `ExecuteInTransactionAsync(op, isolation)` | أكتر من Save لازم ينجحوا مع بعض، أو قراءة ثم كتابة من غير سباق (`Serializable`) |
| `EnqueuePostCommitAction` | حاجة جانبية (إيميل، Cache) تتنفذ بعد الـ Commit بس |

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
- **الـ Retry:** الـ Transaction كلها بتتنفذ جوه الـ Execution strategy، فلو حصل خطأ مؤقت العملية كلها بتتعاد من الأول.
- **الأحداث:** `DomainEventsInterceptor` بيبعت الأحداث فوراً بعد Save عادي، أما جوه Transaction فبيحطها Post-commit (عمرها ما بتتبعت لو حصل Rollback).

## الـ Repositories

`IRepository<TAggregate, TId>` في الـ SharedKernel (GetById / Add / Remove بس)، و `EfRepository<TContext, TAggregate, TId>` في الـ Infrastructure. متاخدة من `IGenericRepository` في NexusCore مع تعديلين: **للـ Aggregates بس**، و **مفيش `IQueryable` طالع برا**. كل Aggregate ليه Interface خاص بيه في الـ Application (مثلاً `IStoreRepository`) فيه الدوال اللي محتاجها بس، والتطبيق بيعمل Override لـ `QueryForLoad` عشان يحمّل الأبناء. القراءات الخاصة بالشاشات بتروح للـ Query handlers (AsNoTracking)، مش للـ Repository.

## التسمية والأنواع المشتركة

- **snake_case** لكل الجداول والأعمدة (EFCore.NamingConventions)، والـ Filters المكتوبة SQL لازم تبقى snake_case.
- `Currency` ← كود ISO (3 حروف)، و `LocalizedText` ← `jsonb`، و decimal ← (18,4). ده متسجل في `ModuleDbContext.ConfigureConventions` لكل الموديولز.
