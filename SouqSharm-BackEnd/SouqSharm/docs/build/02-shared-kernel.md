# 02 — SharedKernel

`SouqSharm.SharedKernel` هو النواة اللي كل الموديولز بتبني عليها. **نقي تماماً**: مفيهوش EF Core ولا ASP.NET ولا أي Provider خارجي.

> المبدأ (من وثيقة المعمارية): نحط هنا اللي مشترك فعلاً بين كل الموديولز بس. أي حاجة خاصة بموديول واحد تفضل جواه.

## المحتوى

### `Domain/`

| النوع | الوصف |
|---|---|
| `Entity<TId>` | كيان بيتعرف بالـ Id. المساواة = نفس النوع + نفس الـ Id. فيه constructor فاضي protected لـ EF Core. |
| `AggregateRoot<TId>` | جذر الـ Aggregate. هو اللي بيعمل `Raise` للـ Domain Events، وهو بس اللي يتحمّل/يتحفظ من Repository. |
| `IDomainEvent` / `DomainEvent` | حدث داخل الدومين. `EventId` من نوع Guid v7 (مرتب زمنياً)، والوقت **بيتبعت من بره** (من `IClock`) عشان الاختبار. |
| `IHasDomainEvents` | تستخدمه الـ Infrastructure لتجميع الأحداث بعد الحفظ (وبعدين Outbox). |
| `ValueObject` | قيمة تتقارن بمكوناتها. للحالات البسيطة استخدم `sealed record`. |
| `IStronglyTypedId<T>` | للـ IDs المميزة، مثلاً `BusinessId` بدل `Guid`. |
| `IAuditable` / `ISoftDeletable` | أعمدة التدقيق والحذف المنطقي؛ الـ Infrastructure بتملاها تلقائياً. |

مثال Strongly Typed Id:
```csharp
public readonly record struct BusinessId(Guid Value) : IStronglyTypedId<Guid>
{
    public static BusinessId New() => new(Guid.CreateVersion7());
}
```

### `Results/`

| النوع | الوصف |
|---|---|
| `Result` / `Result<T>` | نتيجة عملية ممكن تفشل لسبب Business. تحويلات ضمنية من القيمة ومن `Error`. `Value` بيرمي Exception لو النتيجة فاشلة. `Match` لتنفيذ فرع النجاح أو الفشل. |
| `Error` | **مفتاح** من الكتالوج (`Code`) + `Parameters` للرسالة + `Field` اختياري. **مفيهوش نص رسالة ولا نوع ولا HTTP** — دول في الكتالوج. |
| `ValidationError` | مفتاحه `GEN.Validation`، وبيجمع أكتر من خطأ كل واحد معاه `Field`. |
| `ResultExtensions` | `Map`، `Bind`/`BindAsync`، `Tap`، `Ensure`، `MapAsync` + `Result.Combine` — راجع [SoftwareDesigns/01](../SoftwareDesigns/01-results-and-errors.md). |
| `ErrorType` | أنواع الأخطاء كما في الكتالوج؛ الـ Hosting بيستخدمها للـ HTTP. |

### `Errors/`

| الملف | الوصف |
|---|---|
| `SharedKernelErrorCodes.cs` | المكان الوحيد في الكود اللي فيه مفاتيح الـ SharedKernel (`GEN.*` و `SK.*`). |
| `SharedKernel.errors.json` | كتالوج الـ SharedKernel: النوع والـ HTTP والرسايل بالتلات لغات. |
| `ErrorDefinition.cs` | تعريف خطأ بعد التحقق + `FormatMessage`. |
| `ErrorCatalog.cs` | يدمج ويتحقق من كل الكتالوجات (`FromJson`) — بدون قراءة ملفات. |
| `ErrorCatalogSource.cs` / `ErrorCatalogException.cs` | محتوى ملف كتالوج / خطأ التحقق بكل المخالفات. |

التصميم الكامل: [05-error-catalog](05-error-catalog.md). القرار: [ADR-0003](adr/0003-result-pattern.md).

```csharp
public Result<Money> Add(Money other)
{
    if (other.Currency != Currency)
        return MoneyErrors.CurrencyMismatch(Currency, other.Currency);   // مفتاح + left/right

    return new Money(Amount + other.Amount, Currency);
}
```

### `Abstractions/`

| النوع | الوصف |
|---|---|
| `IUnitOfWork` | `SaveChangesAsync` — حفظ العملية كلها كـ Transaction واحدة. |
| `ICurrentUser` | المستخدم الحالي (Id، مسجل دخول؟، اللغة المفضلة). التنفيذ في Hosting. |
| `ICurrentBusiness` | الشركة اللي الطلب شغال باسمها (المستخدم ممكن يكون عضو في أكتر من شركة). |
| `IDomainEventDispatcher` / `IDomainEventHandler<T>` | نشر الأحداث بعد الحفظ. التنفيذ في `SharedKernel.Infrastructure`. |
| `IErrorCatalog` | قراءة كتالوجات الأخطاء (`All`، `TryGet`). التنفيذ `ErrorCatalog` في `Errors/`. |
| الوقت | **الكل بيستخدم `IClock`** (`SharedKernel.Abstractions`)، وهو فوق `TimeProvider` المدمج في .NET (`SystemClock` هو الوحيد اللي بيلمسه، ومسجل كـ `TimeProvider.System`). ممنوع حقن `TimeProvider` أو استخدام `DateTime`/`DateTimeOffset` `Now/UtcNow/Today` في أي كود تاني: `kmg.py verify` بيفشل لو حصل. |

### `Primitives/`

| النوع | الوصف |
|---|---|
| `LanguageCode` | Arabic / English / Russian + تحويل من وإلى ISO (`ar`, `en`, `ru`). |
| `LocalizedText` | نص بلغة واحدة أو أكتر. لازم لغة واحدة على الأقل. `Get(lang, fallback)` بيرجع اللغة المطلوبة ← البديلة ← أي لغة موجودة. |
| `Currency` | EGP, USD, EUR, RUB (عدد الخانات العشرية لكل عملة). `FromCode` لا يفرق بين الحروف الكبيرة والصغيرة. |
| `Money` | مبلغ **غير سالب** + عملة. Add/Subtract بيرفضوا اختلاف العملة؛ Multiply بيقرّب Half-Away-From-Zero. |

> ملاحظة محاسبية: `Money` مخصص للأسعار والإجماليات والرسوم. الأرصدة والقيود (اللي ممكن تكون بالسالب) هيكون ليها نوع خاص في موديول المحاسبة.

### `Paging/`

| النوع | الوصف |
|---|---|
| `PageRequest` | الصفحة والحجم، وأي قيمة برة الحدود بتتعدل (الحجم الأقصى 100) |
| `PagedList<T>` | العناصر + TotalCount و TotalPages و HasNext/HasPrevious + `Map` |
| `SortMap<T>` | الحقول المسموح الترتيب بيها، وبيفهم صيغة زي `"name,-price"`. أي حقل تاني بيرجع `SK.Sort.UnknownField` |

## اللي **مش** في الـ SharedKernel (عن قصد)

- Generic Repository / Base Service — كل موديول يعرّف Repository خاص بالـ Aggregate بتاعه.
- Guards مخصصة — نستخدم `ArgumentNullException.ThrowIfNull` و `ArgumentException.ThrowIfNullOrWhiteSpace` المدمجين.
- أي Interface لـ Provider خارجي (دفع، خرائط، إشعارات) — مكانها في Shared Services / Infrastructure.

## الاختبارات

موجودة في `tests/SouqSharm.SharedKernel.UnitTests` — التفاصيل في [testing/01-unit-tests](../testing/01-unit-tests.md).
