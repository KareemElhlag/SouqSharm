# ADR-0006 — Unit of Work و Repositories (متاخدة من NexusCore)

- **الحالة:** معتمد — 2026-11-29
- **المصدر:** `NexusCore/services/shared/SharedKernel.NexuseCore` (`IGenericRepository`، `IUnitOfWork`، `TransactionBehavior`)

## السياق
NexusCore فيه Repository عام لأي Entity (`GetAll` بيرجع `IQueryable`، و `Find`، و `FindWithIncludes`)، و UoW بيعمل Transactions (Execution strategy، و Serializable، و Post-commit actions) عن طريق Pipeline behavior في MediatR. إحنا من غير MediatR (ADR-0005)، والتصميم بيمنع Repository عام لأي Entity.

## القرار
1. **الـ UoW:** ناخد الأفكار كلها، بس كدوال على `IUnitOfWork` نفسه بدل Behavior: `ExecuteInTransactionAsync(op, isolation)` و `EnqueuePostCommitAction`. الـ Rollback بيحصل تلقائي لو الـ `Result` فاشل أو حصل Exception. النداء المتداخل بيدخل في نفس الـ Transaction. التطبيق في `ModuleDbContext`.
2. **الـ Repository:** `IRepository<TAggregate, TId>` صغير (GetById/Add/Remove) للـ Aggregate roots بس، و `EfRepository` كـ Base. كل Aggregate ليه Interface خاص بيه، و **مفيش `IQueryable` بيطلع من الـ Infrastructure**.
3. الـ Domain events جوه Transaction بتتبعت **بعد الـ Commit** بس.

## النتائج
- ➕ نفس قوة NexusCore في الـ Transactions، ومن غير Magic: الـ Handler بيختار صراحةً.
- ➕ الـ Application مش بيعرف EF، وكل استعلام ليه اسم واضح وسهل نختبره.
- ➖ كل Aggregate محتاج Interface + Class (صغيرين).
- ➖ الأحداث لسه In-process (لو البرنامج وقع بعد الـ Commit وقبل الإرسال، الحدث بيضيع)، والحل هو الـ Outbox لاحقاً.
