<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: Endpoints للمتجر والمنتجات + Object Storage للصور

## Goal and scope
فتح كل الـ use cases اللي اتعملت في Stores و Listings و Reviews كـ HTTP endpoints (تاجر / فريق / عام)، وتكملة الناقص اللي اتقترح
(قوايم وبحث، فئات المتاجر، إعدادات المتجر، طوابير المراجعة، تعديل الـ variant، إلغاء الأرشفة، حركة المخزون، عروضي/العروض المستنية)،
وبناء خدمة تخزين ملفات مشتركة على شكل Object Storage (abstraction + مزود محلي + تتبع الرفع) ليها endpoints رفع وقراءة ومسح،
وربط صور المتجر والمنتج بيها (لازم الملف يكون مرفوع من نفس الشخص ولنفس الغرض)، وتسجيل الموديولات في الـ host.
الترتيب: (1) Storage، (2) Stores، (3) Listings، (4) Reviews endpoints، (5) الربط بالـ host والتوثيق. commit لكل جزء.

## Non-goals
- Commerce endpoints (السلة والطلبات) — طلب منفصل.
- مزود سحابي حقيقي (S3/Azure/MinIO): الـ abstraction بيسمح بيه، بس المزود الوحيد دلوقتي "local".
- Migrations: مش هتتعمل هنا (`feature/initial-migrations` بيتعمل بعد الدمج)، ومفيش تعديل في ملفات migrations موجودة.
- تصغير الصور/thumbnails، و viewer للـ 360، و CDN.
- تشغيل الاختبارات المتكاملة اللي محتاجة جداول Stores/Listings/Storage (مفيش migrations ليهم).

## Domain and invariants
- Storage: `StoredObject` (Id، Key، Bucket/Purpose، OwnerUserId، ContentType، Size، Sha256، State Uploaded→Attached، CreatedAtUtc، AttachedAtUtc).
  ثوابت: الـ Key بيتولد من السيرفر بس (`{purpose}/{yyyy}/{MM}/{guid}{ext}`) ومفيش path من العميل؛ النوع من أول bytes (jpeg/png/webp) مش من الامتداد؛
  الحجم ≤ الحد؛ ملف Attached مينفعش صاحبه يمسحه؛ الملف بيتربط مرة لغرض واحد. اختبارات: `StoredObjectTests`، `ImageSniffingTests`، `LocalObjectStorageTests` (path traversal).
- Stores: `Store.SearchText` (اسم بكل اللغات + الرقم، lowercase) بيتحدث مع الموافقة على البيانات؛ `RemoveMediaById`؛ commands جديدة على دوال الدومين الموجودة
  (`ChangeCategory`، `ChangeCurrency` بيترفض لو فيه منتجات، `SetDirectContact`، `SetLocation`). `StoreCategory` CRUD (Create/Rename/SetDefaultCapabilities/SetDirectContact).
- Listings: `Product.SearchText` بيتحدث مع أي تغيير محتوى/موافقة؛ `UpdateVariant` (لون/مقاس/SKU، بيرجّع Pending زي أي تعديل محتوى)؛ `Unarchive` (بيرجع Pending).
- كل حالة جديدة ليها unit test في نفس مشروع الاختبارات بتاع الموديول.

## Contracts
- `SharedServices.Contracts/Storage`: `IObjectStorage : IProvider` (Put/OpenRead/Delete/Head) بدل `IFileStorage` (اتشال، مكانش ليه تنفيذ)،
  `IStoredObjects` للموديولات (`ClaimAsync(key, ownerId, purpose)` → يتأكد ويعلّم Attached، `GetReadUrlAsync(key)`، `ReleaseAsync(key)`).
- Storage API (`api/files`): POST `api/files` (multipart، purpose=store-media|product-media، Auth: Merchant) → 201 {key,url,size,contentType}؛
  GET `api/files/mine` (ملفاتي غير المربوطة)؛ DELETE `api/files/{id}` (المالك، غير مربوط)؛ GET `api/files/content/{**key}?exp&sig` (AllowAnonymous، توقيع HMAC بمدة).
- Stores API: `api/merchant/store` (GET، PUT profile، PUT location، POST/PUT/DELETE media، GET reviews)،
  `api/admin/stores` (POST، GET list، GET {id}، GET review-queue، owner POST/PUT/DELETE، activate/suspend/restore/close، suspend-with-owner/restore-with-owner،
  capabilities، 360-media، category، currency، direct-contact، location، profile-revisions approve/reject، media approve/reject)،
  `api/admin/store-categories` (POST، PUT، GET)، عام: `api/stores` (GET list)، `api/stores/{id}` (GET)، `api/store-categories` (GET).
- Listings API: `api/merchant/products` (POST، GET list، GET/PUT {id}، variants POST/PUT/DELETE، extras POST/PUT/DELETE، media POST/DELETE، archive، unarchive، stock-movements)،
  `api/merchant/stock` (PUT)، `api/merchant/stock/import` (POST CSV)، `api/merchant/offers` (POST، GET، PUT، DELETE)،
  `api/admin/products` (GET pending، GET {id}، approve، reject)، `api/admin/offers` (GET pending، approve، reject)، `api/admin/stores/{id}/inventory-sync`،
  `api/admin/product-categories` (POST، PUT، GET)، عام: `api/products` (GET بحث/فلترة)، `api/products/{id}`، `api/product-categories` (شجرة)، `api/offers`.
- Reviews API: `api/{stores|products}/{id}/reviews` (GET عام، PUT mine، DELETE mine)، `api/admin/reviews/{id}` (DELETE).
- الردود: 200/201/204، والأخطاء بنفس الشكل الموحد. `AuthPolicies` بتتنقل لـ `Api.Shared` عشان كل الموديولات تستخدمها.

## Persistence and migration
- schema جديد `storage`: جدول `stored_objects` (unique على key، index على owner+state).
- `stores.stores.search_text`، `listings.products.search_text` (text، index عادي دلوقتي؛ trigram بعدين).
- مفيش migrations في الطلب ده: هتتولد كلها في `feature/initial-migrations`. Rollback = الرجوع للـ commit السابق (مفيش بيانات).

## Security and isolation
- التاجر بيتحدد من الـ JWT بس (مفيش storeId/merchantId من الـ body)، والمنتج لازم يكون في متجره وإلا NotFound (موجود).
- الفريق: `stores.manage` للمتاجر وفئاتها، `catalog.manage` للمنتجات وفئاتها والعروض، `moderation` للتقييمات، `stock.manage` للمزامنة.
- الرفع: Merchant بس، rate limit، حد حجم (افتراضي 10MB، قرار كريم)، صور jpeg/png/webp بالفحص الحقيقي، Key من السيرفر، ومفيش path traversal.
  ربط ملف بمتجر/منتج بيتأكد إن صاحبه هو اللي بيربط وإن الغرض صح. روابط القراءة موقّعة HMAC بمدة (الافتراضي ساعة) والسر من الإعدادات.
- العام بيشوف بس: متاجر Active، صور متوافق عليها، منتجات Visible.

## Errors and messages
- كتالوج جديد `Storage.errors.json` (STG.*): FileRequired، TooLarge(max)، TypeNotAllowed، PurposeInvalid، NotFound، NotOwner، AlreadyAttached، LinkInvalid. (en/ar/ru)
- Stores: `STR.Category.NotFound` موجود؛ إضافة `STR.Category.SlugTaken` لو مش موجود. Listings: `LST.Product.NotArchived`.
- إصدارات الكتالوجات بتزيد minor.

## Test plan
- Unit: Storage (sniffing، key، حالات StoredObject، المزود المحلي وحماية المسارات، التوقيع والانتهاء)، Stores (SearchText، الأوامر الجديدة، فئات المتاجر،
  عزل التاجر في الصور)، Listings (UpdateVariant/Unarchive، SearchText).
- Architecture: الـ Controllers الجديدة في مشاريع `*.Api` بس، كل action عليه سياسة أو AllowAnonymous صريح (`ControllerSecurityTests` الموجود)، و `api/admin` لازم صلاحية.
- Integration (HTTP): رفع ملف ورفض نوع غلط وحجم كبير، والوصول للـ admin من غير صلاحية = 403، والتاجر مش بيشوف متجر غيره.
  (اللي محتاج جداول هيتكتب ومش هيتشغل لحد الـ migrations.)

## Time and dependencies
- كل الوقت من `IClock` (التوقيع، الانتهاء، تواريخ الرفع، مهمة التنظيف). مفيش خدمات خارجية؛ المزود المحلي على الديسك.
- مهمة تنظيف يومية: تمسح الملفات Uploaded اللي عدّى عليها 24 ساعة من غير ربط.

## Documentation plan
- جديد: `SouqSharm-BackEnd/SouqSharm/docs/build/17-object-storage.md`، `SouqSharm-BackEnd/SouqSharm/docs/build/18-marketplace-endpoints.md` (كل الـ endpoints والصلاحيات).
- تحديث: `SouqSharm-BackEnd/SouqSharm/docs/build/16-marketplace-core.md` (الباقي)، `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md` (إعدادات Storage)، `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
- إعدادات: `Storage:Local:RootPath`، `Storage:MaxUploadBytes`، `Storage:SigningKey` (مطلوب برا الـ Development)، `Providers:ObjectStorage:Default=local`.
- الترتيب: الكود والإعدادات، وبعدها الـ migrations. الرجوع: revert للفرع، وفولدر الملفات المحلي ممكن يتمسح.
