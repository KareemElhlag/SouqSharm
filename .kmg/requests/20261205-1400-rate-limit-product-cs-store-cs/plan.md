<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan (update-feature): قفل جزء المتجر والمنتجات

## Current behavior
- `POST api/files` (`SouqSharm-BackEnd/SouqSharm/src/SharedServices/Storage/SouqSharm.SharedServices.Storage.Api/Controllers/FilesController.cs`) عليه الـ rate limit العام بس (`Platform:RateLimiting:PermitLimit`، 100 في الدقيقة)، من `SouqSharm-BackEnd/SouqSharm/src/Hosting/SouqSharm.Api.Shared/Platform/PlatformServiceExtensions.cs`.
- `BrowseProductsHandler` (`SouqSharm-BackEnd/SouqSharm/src/Modules/Listings/SouqSharm.Listings.Application/Catalog/PublicCatalog.cs`) و `ListActiveOffersHandler` (`SouqSharm-BackEnd/SouqSharm/src/Modules/Listings/SouqSharm.Listings.Application/Offers/OfferUseCases.cs`) بيجيبوا الصفحة الأول، وبعدين بيشيلوا منها منتجات المتاجر اللي مينفعش تبيع، فالصفحة ممكن ترجع أقصر و `totalCount` مش مظبوط.
- `SouqSharm-BackEnd/SouqSharm/src/Modules/Listings/SouqSharm.Listings.Domain/Products/Product.cs` (644 سطر) و `SouqSharm-BackEnd/SouqSharm/src/Modules/Stores/SouqSharm.Stores.Domain/Stores/Store.cs` (645 سطر) فوق حد الـ 500.

## Change
1. Policy جديدة `RateLimitPolicies.Uploads` (لكل مستخدم أو IP): `Platform:RateLimiting:UploadPermitLimit` (30) و `UploadWindowSeconds` (60)، وعليها `POST api/files` بـ `[EnableRateLimiting]`.
2. عقد جديد في Stores.Contracts اسمه `IStoreSellingIndex.ListStoresThatCannotSellAsync()`: المتاجر اللي مش Active أو معندهاش capability المنتجات (query واحد في Stores.Infrastructure). Listings بيبعت القايمة دي للـ SQL (`NOT (store_id = ANY(@ids))`)، فالصفحة و `totalCount` يبقوا مظبوطين. الـ post-filter اتشال من الكتالوج والعروض.
3. تقسيم `Product` و `Store` لـ partial classes حسب المسؤولية (المخزون، والـ variants والإضافات، والصور، والمراجعة، والحالة، والإعدادات). من غير أي تغيير في السلوك.

## Compatibility and contract diff
عقد جديد بس (`IStoreSellingIndex`)، و `IStoreDirectory` زي ما هو. `CatalogFilter` بيزيد عليه `ExcludedStoreIds`، و `IOfferQueries.ListActiveAsync` بيزيد عليه باراميتر. الـ HTTP زي ما هو، ما عدا إن الرفع ممكن يرجع 429 بعد 30 في الدقيقة.

## Data and migration impact
مفيش تغيير في الـ schema.

## Regression risk and tests to update
- `OfferTests.OffersSection_DropsStoresThatCannotSell` و `FakeOfferQueries` بيتعدلوا على الطريقة الجديدة.
- اختبارات جديدة: الكتالوج بيبعت المتاجر المستبعدة للـ query، وفهرس Stores بيرجّع Draft و Suspended و Closed واللي معندوش capability.
- التقسيم: كل الاختبارات الموجودة لازم تعدّي زي ما هي.

## Security and isolation impact
حد للرفع بيقلل الإساءة (ملء الديسك). مفيش تغيير في الصلاحيات.

## Time and dependencies
مفيش وقت جديد. Listings بيعتمد على عقد Stores.Contracts (مسموح).

## Documentation to update
`SouqSharm-BackEnd/SouqSharm/docs/build/17-object-storage.md` (الحد)، و `SouqSharm-BackEnd/SouqSharm/docs/build/18-marketplace-endpoints.md` (الحدود المعروفة)، و `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md`، و `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollback
Revert الـ commits. مفيش بيانات بتتأثر.
