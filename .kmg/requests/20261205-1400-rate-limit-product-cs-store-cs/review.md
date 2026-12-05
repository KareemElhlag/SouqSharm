<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: قفل جزء المتجر والمنتجات: Rate limit للرفع، وصفحات الكتالوج تبقى كاملة دايماً، وتقسيم Product.cs و Store.cs

## Plan conformance
<!-- Does the diff implement exactly the approved plan? Anything added, dropped or changed without a recorded reason? -->
التلات نقط زي الخطة بالظبط (`e23fa92`): policy `uploads`، و `IStoreSellingIndex` والاستبعاد جوه الـ query، والتقسيم لـ partial classes. مفيش إضافات.


## Architecture and layering
<!-- Layer boundaries, ownership, naming, reuse of existing building blocks, no business rules in controllers. -->
Listings بيعتمد على عقد في Stores.Contracts بس. التنفيذ query واحد في Stores.Infrastructure، والـ partials في نفس المشروع ونفس الـ namespace.


## Correctness and invariants
<!-- Each invariant from the plan and the test that pins it; concurrency, idempotency, edge cases. -->
الصفحة و `totalCount` بيتحسبوا بعد الاستبعاد (`OffersSection_LeavesOutStoresThatCannotSell_InsideTheQuery`). التقسيم نقل الكود زي ما هو، وكل الاختبارات الموجودة عدّت.


## Security and isolation
<!-- Authorization, owner/store isolation, validation, secrets, logs without personal data, abuse cases. -->
الحد مفتاحه المستخدم، ولو مفيش مستخدم يبقى الـ IP، و 429 بالرد الموحد. مفيش تغيير في الصلاحيات.


## Contracts and errors
<!-- Request/response and error codes match the plan; catalog entries in all languages; backward compatibility. -->
عقد جديد `IStoreSellingIndex`. `CatalogFilter` بيزيد عليه `ExcludedStoreIds` (اختياري)، و `IOfferQueries.ListActiveAsync` بيزيد عليه باراميتر (داخلي). الـ HTTP زي ما هو، ما عدا 429 للرفع.


## Time, performance and reliability
<!-- IClock only; queries bounded; timeouts, retries, cancellation; no N+1. -->
query بيرجّع ids المتاجر اللي مينفعش تبيع، وبتتبعت `= ANY(array)`. لو العدد بقى ضخم (آلاف المتاجر المقفولة) نعمل cache قصير. مفيش وقت جديد.


## Tests
<!-- What was added/changed, what the run showed, what is still untested and why. -->
Visual Studio: 645 نجحوا، 0 فشلوا، 118 Skipped (Docker مش شغال). اختبار `StoreSellingIndex` نفسه محتاج داتابيز، فاتأجل مع الـ migrations.


## Findings and decisions
<!-- Each finding as defect / gap / decision, and how it was handled (fixed, accepted with owner, deferred). -->
1. Decision — الاستبعاد بقايمة ids بدل نسخ حالة المتجر، فمفيش مزامنة ولا عمود جديد ← مقبول (كريم وافق).
2. Gap — اختبار persistence للفهرس ← مؤجل مع الـ migrations.

