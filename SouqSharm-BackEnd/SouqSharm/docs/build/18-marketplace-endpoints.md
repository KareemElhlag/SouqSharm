# 18 — Endpoints السوق (المتاجر، المنتجات، العروض، التقييمات)

> الطلب: `.kmg/requests/20261205-1210-endpoints-abstraction-object-storage-end`. الفرع: `feature/marketplace-endpoints`، فوق `feature/marketplace-cleanup`.
> الموديولات المسجلة في الـ host: Storage، Stores، Listings، Reviews، Commerce (من `feature/marketplace-closeout`). القايمة الكاملة للسيستم في [19](19-system-overview.md).

## قواعد عامة
- **التاجر**: `[Authorize(Policy = account:merchant)]`. المتجر بيتحدد من ربط الحساب بس، ومنتج متجر تاني بيرجع 404.
- **الفريق**: كل `api/admin/*` محتاج صلاحية: `stores.manage` (المتاجر وفئاتها)، `catalog.manage` (المنتجات والعروض وفئات المنتجات)، `stock.manage` (المزامنة)، `moderation` (التقييمات). فيه اختبار معماري بيتأكد من ده.
- **العام**: `AllowAnonymous`، وبيظهر بس المتاجر Active والمنتجات المتوافق عليها والصور المتوافق عليها.
- **الصور**: ارفع الأول على `POST api/files`، وابعت الـ `fileKey` اللي رجع. الردود فيها `url` موقّع ومؤقت ([17](17-object-storage.md)).
- **القوايم**: `page` و `pageSize` (الافتراضي 20 والحد 100). الرد `{ items, page, pageSize, totalCount, totalPages, hasPrevious, hasNext }`.
- **الأخطاء**: الشكل الموحد. الترجمات (`names`/`descriptions`) بتتبعت `iso → text` بكل اللغات المفعلة.

## المتجر — التاجر (`api/merchant/store`)
| الطلب | الدور |
|---|---|
| GET `` | متجري: الحالة والفئة والعملة والنصوص والتعديل المستني والصور بحالاتها وسجل الحالات. |
| PUT `profile` | تعديل الاسم والوصف بلغتي. بيستنى الفريق، والنسخة القديمة بتفضل ظاهرة (202 + revisionId). |
| PUT `location` | الموقع على طول من غير موافقة (قرار كريم). لو الإحداثيات فاضية بيتمسح. |
| POST `media` | صورة جديدة (`logo`/`cover`/`gallery`، و `image`/`panorama360`)، بتبقى Pending. |
| PUT `media/{mediaId}` | تغيير الصورة. المتوافق عليها بترجع Pending. |
| DELETE `media/{mediaId}` | حذف صورة (ملفها بيتعمله release). |
| GET `reviews` | تقييمات متجري (موديول Reviews). |

## المتجر — الفريق (`api/admin/stores`، `stores.manage`)
| الطلب | الدور |
|---|---|
| POST `` | متجر جديد Draft. الرقم `SS-…` بيطلع أوتوماتيك. |
| GET `?status&categoryId&search` | القايمة. البحث في الرقم والاسم بكل اللغات. |
| GET `review-queue` | تعديلات البيانات والصور المستنية، الأقدم الأول. |
| GET `{id}` | التفاصيل. |
| POST / PUT / DELETE `{id}/owner` | ربط تاجر، أو نقل الملكية، أو فك الربط. |
| POST `{id}/activate` · `suspend` · `restore` · `close` | الحالة. الإيقاف والقفل بسبب. |
| POST `{id}/suspend-with-owner` · `restore-with-owner` | المتجر وحساب صاحبه مع بعض. |
| PUT `{id}/capabilities` · `360-media` · `category` · `currency` · `direct-contact` · `location` | الإعدادات. العملة بتترفض لو المتجر عنده منتجات (`STR.Currency.LockedByListings`). |
| POST `{id}/profile-revisions/{rev}/approve` · `reject` | مراجعة البيانات (الموافقة معاها الترجمات). |
| POST `{id}/media/{mediaId}/approve` · `reject` | مراجعة الصور. اللوجو أو الكافر الجديد بيشيل القديم. |

**فئات المتاجر**: `api/admin/store-categories` (GET، POST، PUT `{id}`)، وللعامة GET `api/store-categories`.

## المتجر — عام
| الطلب | الدور |
|---|---|
| GET `api/stores?categoryId&search` | المتاجر Active مع اللوجو. |
| GET `api/stores/{id}` | صفحة المتجر: النصوص، والصور المتوافق عليها، والموقع، والتواصل المباشر. |
| GET `api/stores/{id}/reviews` | التقييمات + العدد والمتوسط. |

## المنتجات — التاجر (`api/merchant/products`)
| الطلب | الدور |
|---|---|
| POST `` | منتج جديد Pending بعملة المتجر. |
| GET `?state` | منتجاتي (Pending / Approved / Rejected / Archived). |
| GET / PUT `{id}` | التفاصيل والتعديل. أي تعديل في المحتوى بيرجّع المنتج Pending. |
| POST / PUT / DELETE `{id}/variants[/{vid}]` | الألوان والمقاسات. التعديل (جديد) بيغير اللون والمقاس والـ SKU والمخزون بيفضل زي ما هو. |
| POST / PUT / DELETE `{id}/extras[/{eid}]` | الإضافات. |
| POST `{id}/media` · DELETE `{id}/media?fileKey=` | صور المنتج. |
| POST `{id}/archive` · `unarchive` | الأرشفة، والرجوع منها (جديد، بيرجع Pending: قرار كريم). |
| GET `{id}/stock-movements` | سجل المخزون (جديد). |
| PUT `api/merchant/stock` | سطور مخزون (`set` أو `add`)، كلها تتنفذ أو ولا واحدة. |
| POST `api/merchant/stock/import` | ملف CSV فيه `sku,quantity` (حتى 1 ميجا). |
| GET / POST / PUT / DELETE `api/merchant/offers[/{id}]` | عروضي (`percent` أو `fixed`، وكل عرض بفترة). |

## المنتجات — الفريق
| الطلب | الصلاحية | الدور |
|---|---|---|
| GET `api/admin/products/pending` · GET `{id}` | catalog.manage | الطابور والتفاصيل. |
| POST `api/admin/products/{id}/approve` · `reject` | catalog.manage | بالـ `version` اللي الفريق شافه. لو المنتج اتغير بعدها بيرجع 409. |
| GET `api/admin/offers/pending` · POST `{id}/approve` · `reject` | catalog.manage | العروض. |
| GET / POST / PUT `api/admin/product-categories` | catalog.manage | شجرة الفئات. |
| POST `api/admin/stores/{id}/inventory-sync` | stock.manage | سحب المخزون من مصدر خارجي. |

## المنتجات — عام
| الطلب | الدور |
|---|---|
| GET `api/products?categoryId&storeId&search&minPrice&maxPrice&sort` | الكتالوج: الفئة بفروعها، والترتيب `newest` / `price` / `-price`، والسعر بعد العرض، والصورة الأولى. |
| GET `api/products/{id}` | صفحة المنتج: المتاح من الألوان والمقاسات والإضافات، والسعر بعد العرض. |
| GET `api/product-categories` | الشجرة (الفئات المفعلة بس). |
| GET `api/offers?categoryId` | قسم العروض مع صورة المنتج. |
| GET / PUT / DELETE `api/products/{id}/reviews[/mine]` | التقييمات. الكتابة لحسابات العملاء (Individual). |

## Commerce
| الطلب | مين | الدور |
|---|---|---|
| GET `api/cart` | عميل | السلة بأسعار النهارده (`priceChanged`)، والإجمالي لكل متجر. |
| POST `api/cart/lines` · PUT / DELETE `api/cart/lines/{lineId}` | عميل | إضافة سطر، وتغيير الكمية، والحذف. |
| POST `api/checkout` (هيدر `Idempotency-Key`، و body اختياري `{ lineIds }`) | عميل **متأكد** | طلب لكل متجر، وخصم المخزون، ورابط WhatsApp. نفس المفتاح بيرجّع نفس الرد. |
| GET `api/orders` · GET `api/orders/{id}` | عميل | طلباتي. |
| GET `api/merchant/orders?status` · GET `{id}` | تاجر | طلبات متجري، قراءة بس. |
| GET `api/admin/order-requests?status&storeId&number&from&to` · GET `{id}` | `orders.manage` | كل الطلبات. |
| POST `api/admin/order-requests/{id}/status` `{ status, note }` | `orders.manage` | Contacted / Paid / Shipped / Delivered / Cancelled (الإلغاء بسبب، والمخزون بيرجع). |

## التقييمات — الفريق
DELETE `api/admin/reviews/{id}` (`moderation`)، بسبب.

## الموجود عند الاتنين (المتجر والمنتج)
| الحاجة | المتجر | المنتج |
|---|---|---|
| موافقة الفريق على المحتوى | تعديل البيانات بيستنى، والقديم ظاهر | المنتج كله بيرجع Pending ويختفي |
| موافقة على الصور | كل صورة لوحدها | جزء من موافقة المنتج |
| ترجمة كل اللغات المفعلة وقت الموافقة | ✅ | ✅ |
| رفع الصور من `api/files` والـ claim والـ release | `store-media` | `product-media` |
| الـ 360 بعلم المتجر | ✅ | ✅ (نفس العلم) |
| بحث نصي (`SearchText`) | الرقم + الاسم | الاسم + SKU + الباركود |
| تقييمات وملخص | ✅ | ✅ |
| عزل التاجر (من الربط بس) | ✅ | ✅ |
| فئات | فئة واحدة (مسطحة) | شجرة |

## حدود معروفة
- القوايم العامة للمنتجات والعروض بتستبعد المتاجر اللي مينفعش تبيع **جوه الـ query** (`IStoreSellingIndex` من Stores)، فالصفحات بتبقى كاملة و `totalCount` مظبوط.
- البحث `LIKE` على عمود نصي عليه index عادي. لما الحجم يكبر هنحتاج `pg_trgm`.
- مفيش migrations للجداول والأعمدة الجديدة (`storage.stored_objects`، و `stores.search_text`، و `listings.search_text`). هتتعمل مع `feature/initial-migrations`، ولحد ما ده يحصل الـ endpoints دي مش هتشتغل على داتابيز حقيقية.
