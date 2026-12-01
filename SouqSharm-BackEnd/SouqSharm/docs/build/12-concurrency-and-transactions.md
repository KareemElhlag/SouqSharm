# 12 — التزامن والـ Transactions (أداة مشتركة لكل الموديولز)

> القرار: [ADR-0011](adr/0011-concurrency-and-transactions.md). الطلب: `.kmg/requests/20261201-1251-feature-concurrency-control-and-transact`.
> العقود في `SouqSharm.SharedKernel` (من غير EF)، والتنفيذ في `SharedKernel.Infrastructure/Persistence/ModuleDbContext.cs`.

## تختار إيه إمتى
| الحالة | الأداة | مثال في الكود |
|---|---|---|
| تعديل عادي على Aggregate (الأغلب) | **Row version** (افتراضي، مش محتاج تكتب حاجة) + `ExecuteInTransactionAsync` لو عايز Retry تلقائي | إنهاء جلسة، قراءة إشعار، نجاح الـ Login |
| أكتر من Save لازم ينجحوا مع بعض | `ExecuteInTransactionAsync` | Reset الباسورد (M3)، التسجيل |
| صف واحد "سخن" والقاعدة في الـ Domain وكل طلب لازم يتعد | **Row lock**: `LockForUpdateAsync(entity)` | عداد محاولات الدخول الغلط (C2) |
| شرط ثم إضافة ومفيش صف واحد نقفله | **Advisory lock**: `AcquireAdvisoryLockAsync("module:purpose:value")` | حدود إرسال الـ OTP (M4)، تخمين الـ OTP |
| عداد بسيط مالوش قاعدة Domain | **Atomic update**: `AtomicUpdateAsync` (`column = column + 1`) | (للمستقبل: المخزون، المشاهدات) |
| قراءة ثم إضافة والـ Locks مش مناسبة | `TransactionIsolation.Serializable` + Retry | قاعدة "منتج واحد لكل خانة" في الاختبارات |
| طابور شغل | `FOR UPDATE SKIP LOCKED` | `OutboxDispatcher` |
| تكرار بيانات (إيميل/رقم) | Unique index في قاعدة البيانات + `AddUniqueConstraintError` | التسجيل |

**القاعدة الذهبية:** الموديول عمره ما يعمل `catch` لـ EF أو لـ `ConcurrencyConflictException` / `UniqueConstraintException` / `LockTimeoutException`. الـ Unit of work بيحولهم لـ `Result` (أو الـ `GlobalExceptionHandler` لو اتنسوا).

## 1) Row version (Optimistic) — الافتراضي
كل Aggregate فيه `Version` (في `AggregateRoot`) ومربوط بعمود `xmin` في PostgreSQL من مكان واحد (`ModelBuilderExtensions.ApplyRowVersions`). `xmin` عمود نظام، فمفيش عمود جديد ولا Migration. حفظ مبني على نسخة قديمة بيفشل بدل ما يكتب فوق تعديل حد تاني.

```csharp
var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
{
    var session = await sessions.GetByIdAsync(id, ct);      // اقرا جوه الـ delegate: ممكن يتعاد
    if (session is null) return SessionErrors.SessionNotFound;
    session.Revoke(reason, clock.UtcNow);
    await unitOfWork.SaveChangesAsync(ct);
    return Result.Success();
}, cancellationToken: ct);                                  // تعارض ← Retry (3 مرات افتراضياً) ← GEN.Conflict
```
- **TPT:** الـ `xmin` على جدول الـ Root بس (`users`). تعديل عمود في جدول الابن بس (`individuals`) بيتلقط لأن أعمدة الـ Auditable (`modified_at_utc`) على الـ Root. أي Aggregate جديد بـ TPT لازم يكون `IAuditable` (اختبار `User`: `ParallelEdits_OfAChildTableColumnOnly_StillConflict`).

## 2) `ExecuteInTransactionAsync` و `TransactionOptions`
| الخاصية | الافتراضي | المعنى |
|---|---|---|
| `Isolation` | `ReadCommitted` | `Serializable` اختياري للقراءة-ثم-الكتابة |
| `MaxRetries` | `Persistence:MaxRetries` (3) | محاولات إضافية بعد تعارض |
| `RetryOnConflict` | `true` | `false`: التعارض يرجع فوراً كخطأ (زي تدوير الـ Refresh token) |
| `ConflictError` | `GEN.Conflict` | خطأ الموديول بدل العام |
| `RollbackOnFailure` | `true` | `false`: اللي اتحفظ قبل `Result` فاشل يتعمله Commit (عدّ رمز OTP غلط) |

- الـ delegate **ممكن يتنفذ أكتر من مرة** (تعارض، 40001، 40P01، خطأ شبكة مؤقت)، والـ ChangeTracker بيتمسح بين المحاولات: اقرا اللي هتعدله جوه الـ delegate، أو اعمل `ReloadAsync` من تاني محاولة.
- **أي Side effect** (إيميل، Cache، HTTP) يا إما بعد ما الـ Method ترجع نجاح، يا إما `EnqueuePostCommitAction` (بيتنفذ مرة واحدة بعد آخر Commit، وعمره ما بيتنفذ بعد Rollback).
- **Nested:** نداء جوه نداء بيدخل في نفس الـ Transaction وبياخد إعدادات الخارجي.
- Lock timeout و Unique violation **مبيتعادوش**.

## 3) Row lock (Pessimistic)
```csharp
// PBKDF2 (بطيء) قبل القفل، مش وهو ماسكه.
var check = passwordHasher.Verify(user.PasswordHash, password);
await unitOfWork.ExecuteInTransactionAsync(async ct =>
{
    await unitOfWork.LockForUpdateAsync(user, cancellationToken: ct);   // SELECT … FOR UPDATE + إعادة قراءة
    if (user.IsLockedOut(now)) return Result.Success(Outcome.AlreadyLocked);
    user.RecordFailedLogin(now);                                        // القاعدة والـ Event في الـ Domain
    await unitOfWork.SaveChangesAsync(ct);
    return Result.Success(Outcome.Counted);
}, cancellationToken: ct);
```
- استخدمه لما كل طلب **لازم** يتحسب (ميتعادش ويضيع) والقاعدة في الـ Domain.
- الـ Timeout افتراضي 2 ثانية ← `GEN.Busy` (503 + `Retry-After: 1`). متعملش شغل بطيء وانت ماسك القفل.
- بيعيد قراءة الـ Entity بعد القفل (الـ Query العادية بترجع النسخة القديمة المتتبعة).
- برا Transaction بيرمي `InvalidOperationException`.

## 4) Advisory lock
```csharp
await unitOfWork.ExecuteInTransactionAsync(async ct =>
{
    await unitOfWork.AcquireAdvisoryLockAsync($"identity:otp-send:{purpose}:{destination}", cancellationToken: ct);
    // cooldown + حدود الساعة واليوم + إضافة الرمز: طلب واحد في المرة لنفس العنوان
    ...
}, cancellationToken: ct);
```
- مفتاح نصي (`<module>:<purpose>:<value>`) بيتحول لـ 64-bit hash؛ بيتفك مع الـ Commit أو الـ Rollback.
- لما مفيش صف واحد تقفله (شرط على عدد صفوف ثم Insert).

## 5) Atomic update
```csharp
await context.AtomicUpdateAsync<Counter>(c => c.Id == id, set => set.SetProperty(c => c.Value, c => c.Value + 1), ct);
```
- جملة UPDATE واحدة: مفيش قراءة ولا Retry ولا ضياع.
- **بتعدي على** الـ ChangeTracker والـ Interceptors (Audit، ModifiedAt) والـ Domain events. لو فيه قاعدة أو Event أو Audit لازم، استخدم Row lock. بتغير `xmin`، فأي نسخة متتبعة من الصف هتتعارض في الحفظ الجاي.
- بتتنادى من Repository بإسم واضح (مش من الـ Handler).

## 6) Unique violations
```csharp
services.AddUniqueConstraintError(IdentityConstraints.UniqueEmail, UserErrors.EmailTaken.ForField("email"));
```
اللي مش متسجل بيرجع `GEN.Duplicate` (409).

## الأخطاء
| الكود | HTTP | إمتى |
|---|---|---|
| `GEN.Conflict` | 409 | تعارض نهائي (من غير Retry أو المحاولات خلصت) |
| `GEN.Duplicate` | 409 | Unique violation مش متربوط بخطأ موديول |
| `GEN.Busy` | 503 + `Retry-After: 1` | القفل ماتاخدش في وقته |

## الإعدادات
`Persistence:MaxRetries` (افتراضي 3). نفس الرقم بيحد إعادة المحاولة بتاعة EF للأخطاء المؤقتة و 40001/40P01 (أقصى انتظار ثانية).

## الاختبارات (20 طلب في نفس اللحظة لكل سيناريو، PostgreSQL حقيقي)
`tests/SouqSharm.SharedKernel.Infrastructure.Tests/ConcurrencyTests.cs`، `tests/SouqSharm.Identity.Infrastructure.Tests/UserConcurrencyTests.cs`، `tests/SouqSharm.Api.IntegrationTests/ConcurrencyApiTests.cs`، و `tests/SouqSharm.ArchitectureTests/RowVersionTests.cs` (كل Aggregate عليه Version ← xmin). محتاجة Docker Desktop شغال.
