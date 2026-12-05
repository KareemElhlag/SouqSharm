<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: Commerce endpoints: السلة والـ Checkout والطلبات للعميل والتاجر والفريق، وتسجيل Commerce في الـ host

## Plan conformance
<!-- Does the diff implement exactly the approved plan? Anything added, dropped or changed without a recorded reason? -->
زي الخطة (`e22f4ff`): كل endpoints العميل والتاجر والفريق، وتسجيل Commerce بإعداداته. الـ Checkout للعميل المتأكد بس (قرار كريم). زيادة: `19-system-overview.md` اتولّد من الـ Controllers.


## Architecture and layering
<!-- Layer boundaries, ownership, naming, reuse of existing building blocks, no business rules in controllers. -->
`Commerce.Api` بيترجم HTTP لـ handlers بس، ومفيهوش EF ولا Api موديول تاني (قواعد Dependency جديدة). ماشي على نفس `ApiControllerBase` و `AuthPolicies`.


## Correctness and invariants
<!-- Each invariant from the plan and the test that pins it; concurrency, idempotency, edge cases. -->
مفيش تغيير في الدومين. قواعد السلة والـ Checkout والحالات متغطية بـ `Commerce.UnitTests` (14 عدّوا). المفتاح من الهيدر (`Checkout_TakesTheIdempotencyKey_FromTheHeader`).


## Security and isolation
<!-- Authorization, owner/store isolation, validation, secrets, logs without personal data, abuse cases. -->
العميل والتاجر من الـ JWT بس، و handlers الطلبات بترجع 404 لطلب حد تاني. الـ Checkout عليه `Individual` و `Verified` الاتنين (`Checkout_NeedsAVerifiedCustomer`). طلبات التاجر GET بس (`MerchantOrders_AreReadOnly`). `api/admin/order-requests` عليه `orders.manage` (`EveryAdminAction_RequiresStaff`).


## Contracts and errors
<!-- Request/response and error codes match the plan; catalog entries in all languages; backward compatibility. -->
الـ records الموجودة، ومفيش مفاتيح أخطاء جديدة. الـ Idempotency-Key بالكتير 100 (`COM.Checkout.KeyRequired`).


## Time, performance and reliability
<!-- IClock only; queries bounded; timeouts, retries, cancellation; no N+1. -->
`OrderExpiryJob` بيشتغل مع التسجيل كل 15 دقيقة (`IClock`). القوايم بصفحات.


## Tests
<!-- What was added/changed, what the run showed, what is still untested and why. -->
Visual Studio: 654 نجحوا، 0 فشلوا، 118 Skipped (Docker). اختبارات HTTP المتكاملة للسلة والـ Checkout مؤجلة لحد الـ migrations.


## Findings and decisions
<!-- Each finding as defect / gap / decision, and how it was handled (fixed, accepted with owner, deferred). -->
1. Decision — الـ Checkout للعميل المتأكد بس ← كريم وافق.
2. Gap — من غير `Commerce:WhatsAppNumber` الرابط بيطلع فاضي ← موثّق، والإعداد مطلوب قبل التشغيل.
3. Gap — اختبارات HTTP ← مؤجلة مع الـ migrations.

