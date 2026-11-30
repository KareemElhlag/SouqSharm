# 02 — Domain Building Blocks

> الكود: `src/SharedKernel/SouqSharm.SharedKernel/Domain` و `Primitives`

## الكيانات

```csharp
public readonly record struct ProductId(Guid Value) : IStronglyTypedId<Guid>
{
    public static ProductId New() => new(Guid.CreateVersion7());
}

public sealed class Product : AggregateRoot<ProductId>, IAuditable, ISoftDeletable
{
    private Product(ProductId id, LocalizedText name, Money price) : base(id) { Name = name; Price = price; }
    private Product() { }                                   // EF Core

    public LocalizedText Name { get; private set; } = null!;
    public Money Price { get; private set; } = null!;

    // IAuditable / ISoftDeletable: setter private عشان الـ interceptors تقدر تملاها
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset? ModifiedAtUtc { get; private set; }
    public Guid? ModifiedBy { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAtUtc { get; private set; }

    public static Result<Product> Create(LocalizedText name, Money price, DateTimeOffset now)
    {
        var product = new Product(ProductId.New(), name, price);
        product.Raise(new ProductCreated(product.Id, now));
        return product;
    }
}
```

| القاعدة | السبب |
|---|---|
| Constructor private، والإنشاء عن طريق `Create` بيرجّع `Result` | محدش يقدر يعمل كيان في حالة غلط |
| Setters private، والتغيير عن طريق دوال بأسماء Business | الحالة بتتغير بس من خلال قواعد الدومين |
| Strongly Typed IDs بـ Guid v7 | مينفعش تبعت `UserId` مكان `ProductId`، والـ v7 مرتبة زمنياً فالـ Index بيبقى أسرع |
| الوقت بييجي parameter (من `IClock`) | الاختبارات بتبقى ثابتة |

## Value Objects

| النوع | متى |
|---|---|
| `sealed record` | قيمة بسيطة كل حقولها بتدخل في المساواة |
| `ValueObject` | لما المساواة محتاجة منطق خاص، زي `LocalizedText` مهما كان ترتيب اللغات |

الموجود: `Money` (غير سالب، وبيمنع خلط العملات)، و `Currency` (EGP و USD و EUR و RUB)، و `LocalizedText` (ar/en/ru مع fallback)، و `LanguageCode`.

## Domain Events

```csharp
public sealed record ProductCreated(ProductId ProductId, DateTimeOffset At) : DomainEvent(At);

internal sealed class NotifyFollowersOnProductCreated(INotificationService notifications)
    : IDomainEventHandler<ProductCreated>
{
    public Task HandleAsync(ProductCreated e, CancellationToken ct) => ...;
}
```
- الـ Aggregate بيعمل `Raise` بس، وبعد `SaveChangesAsync` الـ interceptor هو اللي بينشر.
- الـ Handler بيتسجل في DI جوه الموديول.
- الحدث **حقيقة حصلت** في الماضي: الاسم بصيغة الماضي، ومن غير منطق جواه.

## الواجهات العامة (Abstractions)

| الواجهة | التنفيذ |
|---|---|
| `ICurrentUser` | الـ Hosting، بعد الـ Authentication |
| `ICurrentBusiness` | الـ Hosting، والشركة بتتحدد لكل طلب |
| `IUnitOfWork` | الـ DbContext بتاع الموديول |
| `IDomainEventDispatcher` | `SharedKernel.Infrastructure` |
| `IErrorCatalog` | `ErrorCatalog` |
| الوقت | `IClock` (فوق `TimeProvider` اللي جاي مع .NET) |
