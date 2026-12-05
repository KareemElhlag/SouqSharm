<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: اعمل كل الـ endpoints بتاعة المتجر والمنتجات بالترتيب (الموجودة والمقترحة)، وابني abstraction لـ object storage للصور والـ endpoints بتاعتها، ونفّذ كله وارجع بتقرير التنفيذ واللي موجود عند الاتنين

## Plan conformance
<!-- Does the diff implement exactly the approved plan? Anything added, dropped or changed without a recorded reason? -->
الـ diff بيطبّق الخطة بالترتيب: Storage (`a1b4a05`)، Stores (`082c2e6`)، Listings (`6135859`)، Reviews (`5b02223`)، تسجيل الـ host + الاختبارات المعمارية (`84326c3`)، إصلاحات بعد التشغيل + الـ docs (`e2ab47c`).
فروق متسجلة: (1) الـ Storage 3 مشاريع (Application فيها فولدر Domain، و Infrastructure، و Api) بدل 4، عشان الخدمة صغيرة. (2) قرارات كريم اتطبقت: الموقع من غير موافقة، والرجوع من الأرشيف Pending، والحد 10 ميجا. (3) زيادة على الخطة: صور المنتج في قسم العروض والكتالوج بروابط موقّعة، و `IStoreListings` في Listings.Contracts لقفل العملة. (4) الخطة كانت فيها اختبارات HTTP متكاملة، ودي اتأجلت (شوف Tests).


## Architecture and layering
<!-- Layer boundaries, ownership, naming, reuse of existing building blocks, no business rules in controllers. -->
الـ controllers في مشاريع `*.Api` بس، وبتترجم HTTP لـ commands/queries ومفيهاش business logic. الموديولات بتكلم بعض عن طريق Contracts بس: Stores → `IStoreListings`، والكل → `IStoredObjects`. `AuthPolicies` اتنقلت لـ Api.Shared عشان كل الموديولات تستخدمها. فيه قواعد Dependency جديدة للـ Storage والـ 4 Api projects، و `EveryType_LivesInItsProjectNamespace` بيعدّي. `ProductHandlers.cs` اتقسم لإنه عدّى 500 سطر.


## Correctness and invariants
<!-- Each invariant from the plan and the test that pins it; concurrency, idempotency, edge cases. -->
- StoredObject: الـ key من السيرفر (`StoredObjectTests.Upload_GeneratesTheKey…`)، والـ claim بالصاحب والغرض ومينفعش يتكرر بغلط (`Attach_ChecksOwnerAndPurpose…`)، والمسح بتاع الصاحب بس ولملف مش مستخدم (`OwnerDelete_…`).
- النوع الحقيقي (`ImageTypeTests`)، والتوقيع (`LinkSignerTests`)، وحماية المسار (`LocalObjectStorageTests.Paths_StayInsideTheRoot`)، والحجم (`Upload_RefusesTooLarge…`).
- صور المتجر: claim و release وعزل (`StoreMediaUseCaseTests`، 5). صور المنتج (`ProductMediaAndCatalogTests`). تعديل الـ variant والرجوع من الأرشيف والـ SearchText وشجرة الفئات (`ProductChangesTests`). العملة المقفولة والموقع والفئات (`StoreSettingsTests`).
- **عيب اتكشف واتصلح:** موافقة الفريق كان ممكن تشيل وصف التاجر أو مميزاته لو اتبعتت من غيرها. دلوقتي بترجع `TranslationMissing` (`Approval_CannotDropTheMerchantsDescription`، و `Approve_WithAnOldVersion_IsRefused`).
- الترتيب: الـ claim قبل الحفظ. لو الحفظ فشل، أقصى حاجة ملف Attached محدش بيعرضه (موثّق في 17).


## Security and isolation
<!-- Authorization, owner/store isolation, validation, secrets, logs without personal data, abuse cases. -->
- التاجر من الـ JWT بس، ومنتج أو متجر تاني بيرجع 404. كل `api/admin` عليه `[RequirePermission]`، و `ControllerSecurityTests` بيغطي الـ Api assemblies الجديدة.
- الرفع: Merchant بس، والحد بيتعد وهو بيتقري، والنوع من الـ bytes (الـ SVG والـ PDF مرفوضين)، والـ key من السيرفر و `ObjectKeys.IsValid` قبل أي وصول للديسك.
- الروابط: HMAC-SHA256 بمدة أقصاها 7 أيام، والمقارنة ثابتة الوقت. `Storage:SigningKey` سر ومطلوب برا الـ Development، والتشغيل بيقف من غيره.
- الربط: `ClaimAsync` بيرفض رفعة حساب تاني (`STG.File.NotOwner`).
- مقبول: الرفع عليه الـ rate limit العام بس (100 في الدقيقة)، ومفيش policy مخصوصة.


## Contracts and errors
<!-- Request/response and error codes match the plan; catalog entries in all languages; backward compatibility. -->
الكتالوجات: Storage 1.0.0 جديد (10 مفاتيح، en/ar/ru)، و Stores 1.3.0 (`STR.Status.Unknown`، `STR.Category.SlugTaken`)، و Listings 1.2.0 (`LST.Product.NotArchived`). اختبار تطابق الكتالوج مع الكود موجود للـ Storage. تغييرات بتكسر الـ API الداخلي: `RemoveStoreMediaCommand` بقى بالـ id، و `IFileStorage` اتشال (مكانش ليه تنفيذ)، و `AddStoreMediaCommand` بقى بيرجع Guid. مفيش عميل خارجي اتأثر لإن مكانش فيه endpoints قبل كده.


## Time, performance and reliability
<!-- IClock only; queries bounded; timeouts, retries, cancellation; no N+1. -->
كل الوقت من `IClock` (التوقيع، والانتهاء، والتنظيف، والطوابع). القوايم كلها بصفحات (الحد 100)، والطابور محدود بـ `take`. البحث `LIKE` على عمود عليه index، وده محتاج `pg_trgm` بعدين. التنظيف كل ساعة على دفعات 500، والـ bytes الأول وبعدين الصف. ملاحظة موجودة من قبل: `StockMovements` بتتحمّل مع المنتج كله.


## Tests
<!-- What was added/changed, what the run showed, what is still untested and why. -->
في Visual Studio (tree `e2ab47c`): 763 اتشغلوا، 645 نجحوا، 0 فشلوا، 118 Skipped (اختبارات الداتابيز/Testcontainers، لإن Docker مكانش شغال). أول تشغيل طلّع 4 فشل، واتصلحوا كلهم: بيانات double→decimal في اختبار العروض، واختبار متجر مكتوب غلط، والعيب الحقيقي بتاع الموافقة. اختبارات HTTP المتكاملة (رفع، و 403 من غير صلاحية، وعزل التاجر) **اتأجلت**: محتاجة جداول storage/stores/listings، وده مستني الـ migrations. `dotnet format` وفحص الباكدجز **متشغلوش**.


## Findings and decisions
<!-- Each finding as defect / gap / decision, and how it was handled (fixed, accepted with owner, deferred). -->
1. Defect — الموافقة بتشيل الوصف أو المميزات ← **اتصلح** (`e2ab47c`).
2. Defect (اختبارات) — double→decimal، وتوقع غلط ← **اتصلح**.
3. Gap — مفيش migrations للجداول والأعمدة الجديدة ← **مؤجل** لـ `feature/initial-migrations` (صاحبه: كريم).
4. Gap — اختبارات HTTP المتكاملة ← **مؤجلة** مع الـ migrations.
5. Decision — القوايم العامة بتشيل المتاجر الموقوفة بعد ما الصفحة تيجي، فالصفحة ممكن تبقى أقصر ← **مقبول** (نفس طريقة العروض).
6. Decision — Commerce مش متسجل في الـ host ← **برا الطلب**.
7. Gap — `Product.cs` و `Store.cs` فوق 500 سطر (من الـ baseline) ← **مؤجل** (تقسيم بعدين).
8. Gap — مفيش rate limit مخصوص للرفع ← **مقبول دلوقتي**.

