# ADR-0005 — Handlers من غير MediatR

- **الحالة:** مقبول · **التاريخ:** 2026-11-29

## السياق
MediatR من الإصدار 13 (يوليو 2025) بقى بترخيص مزدوج: RPL-1.5 أو ترخيص تجاري. مجاني بس للشركات اللي دخلها أقل من 5 مليون دولار، وبيحتاج مفتاح ترخيص. آخر إصدار من غير شروط هو 12.5، ومبيتحدثش.

## القرار
**مش هنستخدم MediatR.** بدله واجهات بسيطة في `SharedKernel/Messaging`:

| الواجهة | الاستخدام |
|---|---|
| `ICommand` / `ICommandHandler<TCommand>` | أمر من غير قيمة راجعة |
| `ICommand<TResponse>` / `ICommandHandler<TCommand, TResponse>` | أمر بقيمة راجعة |
| `IQuery<TResponse>` / `IQueryHandler<TQuery, TResponse>` | قراءة بس |

- كل Handler بيرجّع `Result` / `Result<T>`.
- `services.AddHandlersFromAssembly(assembly)` بيسجل كل الـ Handlers، وكل واحد ملفوف في **Logging decorator** بيسجل النوع والنتيجة (مفتاح الخطأ لو فشل) والمدة، من غير الـ payload.
- الـ Endpoint بيعمل inject للـ Handler مباشرة.

## بدائل الـ Pipeline Behaviors (B1 لـ B6)

| Behavior | البديل |
|---|---|
| Validation | Validation Filter (FluentValidation) على الـ Endpoint |
| Logging | Logging decorator + HTTP logging |
| Transaction | `IUnitOfWork.SaveChangesAsync` مرة واحدة في آخر الـ Handler |
| Caching | `HybridCache` جوه الـ Query handler لما نحتاج |
| Authorization | Policies على الـ Endpoint |
| Performance | المدة موجودة في الـ Logging decorator، ومعاها OpenTelemetry لاحقاً |

## النتائج
- ➕ مفيش ترخيص، ولا اعتماد على مكتبة خارجية، والكود أوضح (Go-to-definition بيوديك للـ Handler على طول).
- ➕ بنفس الطريقة نقدر نضيف decorators تانية لو احتجنا (مثلاً Transaction أو Metrics).
- ➖ مفيش `ISender.Send` عام، والـ Endpoint لازم يعمل inject للـ Handler بالنوع بتاعه.
- ✅ اتأكدنا منه: `MessagingTests` (3).
