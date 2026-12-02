# SouqSharm — خطة المتاجر والـ Listings والمنتجات والسلة وطلبات الشراء ولوحات التحكم

Dec 1, 2026 · @Karim Elhlag · مسودة للمراجعة — مفيش كود اتغير

الخطة مبنية على القرارات النهائية الـ 13، ومفيش كود اتغير. **4 موديولات جديدة** (Stores و Listings و Reviews و Commerce) و Identity بيتبسّط لحسابات بس، و **5 أنوية مشتركة** (الموافقة، الترجمات، الميديا، الإعدادات، الأحداث)، على **12 شريحة** بعد المتطلبات. كل شريحة request لوحده في kmg بخطة تتوافق عليها، ومابتتدمجش غير وهي Build + كل الاختبارات + Migration متجربة على قاعدة فاضية.

- **أول نسخة بتبيع بجد** عند شريحة 12 (الأخيرة): العميل بيعمل طلب شراء ويتحول لـ WhatsApp الفريق، والفريق بيغيّر حالة الطلب بإيده.
- **الـ Listing نواة مشتركة** (ترجمات، ميديا، موافقة) والمنتج المادي أول نوع. باقي الأنواع (خدمات، رحلات، فنادق) بتتضاف بعدين من غير ما نلمس النواة.
- **الخطة واقفة على ردك في 19 سؤال** (آخر قسم). اللي بيغيّر التصميم نفسه: المخزون بيتخصم إمتى (Q2)، هل تعديل المخزون والسعر بيرجّع المنتج للمراجعة ويخفيه (Q3)، هل تعديل ملف المتجر بيخفي المتجر كله (Q4)، وهل الـ Checkout بيعمل طلب واحد ولا طلب لكل متجر (Q5).

## (أ) الموجود قدام القرارات

الأساس المشترك جاهز، لكن 3 حاجات موجودة لازم **تتشال أو تتغيّر**: المتجر جوه Identity، و `LocalizedText` كـ jsonb، و"الأنشطة" اللي بتتقدم للموافقة. المسارات تحت `SouqSharm-BackEnd/SouqSharm/src`.

| القرار | الموجود دلوقتي | اللي هيحصل |
| --- | --- | --- |
| 1 المتجر مستقل | `Store : User` (TPT) في `Modules/Identity/…Domain/Stores/Store.cs`، `AccountType.Store`، `RegisterStore`، و `ICurrentBusiness.BusinessId = UserId` (`Hosting/…/Security/ClaimsCurrentUser.cs`). ADR-0009 بيقول "الحساب هو المتجر" | الـ Store وتوثيقه وأنشطته يتشالوا من Identity، وموديول Stores جديد بـ `StoreMembership`. ADR جديد بيلغي ADR-0009 |
| 2 تسجيل التاجر | تسجيل الفرد بيطلب موبايل وباسورد واسم (`Registration/RegisterIndividual`)، ومفيش دور Merchant | نوع حساب Merchant + تسجيل بسيط + Policy واحدة `STR.Merchant.NotVerified` |
| 3 الحالات والإيقاف | حالات المتجر Draft/PendingVerification/Active/Rejected/Suspended/Closed، و `User.Suspend`/`Close` من غير إرجاع ولا سبب ولا فاعل (`Users/User.cs`) | 4 حالات بس + سجل (سبب، فاعل، وقت) + إرجاع + "إيقاف الكل" ذرّي |
| 4 الترجمات | `LocalizedText` jsonb (اسم المتجر، أسماء الأنشطة)، واللغات enum ثابت في الكود (`SharedKernel/…/Primitives/LanguageCode.cs`) | نمط جداول ترجمات (صف لكل لغة) مشترك. الـ enum محتاج قرار (Q12) |
| 4 التصنيف والتواصل | المتجر عنده أنشطة من `identity.activity_types` (retail, restaurant, …) | `store_categories` بـ `AllowsDirectContact` وقدرات افتراضية، والأنشطة تتشال |
| 5 القدرات | مفيش | `store_capabilities` + Policy `CanPublish` |
| 6 الميديا | عقد `IFileStorage` من غير تنفيذ (`SharedServices/…Contracts/Files/IFileStorage.cs`)، و `LogoFileKey`/`CoverFileKey` نص في المتجر | تنفيذ التخزين + `MediaKind` + علم الـ 360 |
| 7 الموافقة | مفيش (فيه موافقة خاصة بالمتجر والأنشطة جوه Identity بس) | نواة موافقة مشتركة في الـ SharedKernel |
| 8 التقييمات | مفيش | موديول Reviews |
| 9 المنتج | مفيش | موديول Listings |
| 10 الفلوس | `Money` و `Currency` (EGP, USD, EUR, RUB) في `SharedKernel/…/Primitives`، ومفيش أسعار صرف | عقد `IExchangeRates` + Cache + مزود خارجي |
| 11 العروض | مفيش | جوه Listings |
| 12–13 السلة والطلب | مفيش، ومفيش إعدادات نظام (رقم WhatsApp) | موديول Commerce + إعدادات نظام |
| لوحة الفريق | مفيش حسابات فريق ولا أدوار ولا endpoints إدارة | حسابات Staff + صلاحيات (أول شريحة) |

**الموجود وهنستخدمه زي ما هو:** الـ Result والـ error catalog (en/ar/ru)، NotificationCenter والـ Outbox بتاعه، Audit trail + `IAuditLog`، أدوات التزامن (Row version لكل Aggregate، `LockForUpdateAsync`، `AcquireAdvisoryLockAsync`، `AtomicUpdateAsync` — ADR-0011)، الجلسات والـ JWT والكوكيز، و OTP.

**ملحوظة على الـ Context:** الموديولات الموجودة فيها Domain/Application/Infrastructure/**Api** والعقود في `SharedServices.Contracts`، مفيش مشروع `Contracts` لكل موديول. الخطة بتضيف مشروع `<Module>.Contracts` لكل موديول جديد زي ما كتبت.

## (ب) الموديولات والـ Aggregates

Identity بيفضل للحسابات بس، و 4 موديولات جديدة بنفس الشكل (Domain / Application / Infrastructure / Api / **Contracts**)، كل واحد بـ schema و DbContext في نفس الداتابيز. مفيش موديول بيقرا جداول غيره.

&#91;embedded content: الموديولات والتواصل بينها · Identity + 4 جديدة + أنوية مشتركة\]

| الموديول (schema) | الـ Aggregates | القواعد اللي يملكها | العقود اللي بيقدمها |
| --- | --- | --- | --- |
| Identity (`identity`) | `User` (Customer / Merchant / Staff)، `UserSession`، `OneTimeCode`، `StaffRole` | الدخول، الإيقاف والإرجاع بسبب وفاعل + إنهاء الجلسات، صلاحيات الفريق | `IUserDirectory` (اسم، لغة، حالة)، `IUserSuspension` |
| Stores (`stores`) | `Store` (ترجمات، لوجو، صور، موقع، تصنيف، عملة، قدرات، علم 360، حالة + سجلها، موافقة الملف، ملخص التقييم)، `StoreCategory`، `StoreMembership` | حالات المتجر، الربط (تاجر واحد لكل متجر ومتجر واحد لكل تاجر)، `CanPublish`، التواصل المباشر | `IStoreDirectory`، `IStoreMembership`، أحداث `StoreStatusChanged`, `StoreCapabilitiesChanged` |
| Listings (`listings`) | `Listing` (نواة: المتجر، النوع، ترجمات، ميديا، موافقة) ← `ProductListing` (سعر، تصنيف، مخزون)، `ProductOffer` (موافقة مستقلة)، `ProductCategory` | الظهور، الموافقة ورجوعها لـ Pending، المخزون، السعر الفعلي بعد العرض | `IListingCatalog` (سعر، عرض، مخزون، ظهور)، `IStockReservations` |
| Reviews (`reviews`) | `Review` (TargetType, TargetId) | تقييم واحد لكل عميل لكل متجر، الإزالة بسبب | حدث `ReviewChanged` |
| Commerce (`commerce`) | `Cart` (نوع السلة)، `OrderRequest` | السلة، نسخ الأسعار، الترقيم، حالات الطلب، رابط WhatsApp | — |

**ليه Listing نواة + نوع في نفس الموديول:** القرار 7 بيقول أي تعديل يرجّع الموافقة لـ Pending. لو تفاصيل المنتج في موديول تاني، كل تعديل للسعر هيبقى عملية على موديولين. في v1 النواة والمنتج في Listings (TPT: جدول `listings` + جدول `product_listings`)، ونوع تقيل زي الفندق ممكن يطلع موديول لوحده بعدين.

**ليه Cart و OrderRequest في موديول واحد (Commerce):** الـ Checkout بيحوّل السلة لطلب ويفضيها في Transaction واحدة، والاتنين صغيرين في v1.

## الأنوية المشتركة

خمس حاجات بتتبني مرة واحدة وكل الموديولات بتستخدمها، عشان القواعد ماتتكررش.

| النواة | المكان | الشكل | بيحل إيه |
| --- | --- | --- | --- |
| الموافقة (Approval) | SharedKernel | `ApprovalState` (Pending / Approved / Rejected) + `ApprovalLog` (من، إمتى، القرار، السبب) كـ owned type؛ `Submit()`، `Approve(actor, expectedVersion)`، `Reject(actor, reason)` | أي تعديل على محتوى Approved يرجّعه Pending ويخفيه (القرار 7). الموافقة بتحمل الـ Version: لو التاجر عدّل بعد ما الفريق فتح الصفحة، الموافقة بترجع 409 بدل ما توافق على نسخة ماشافهاش |
| الترجمات | SharedKernel + كل موديول | جدول ترجمات لكل كيان: (EntityId, LanguageCode, Field, Value) + `SourceLanguage` على الكيان؛ اللغات المتاحة من الإعدادات مش من enum | التاجر بيدخل لغة واحدة (لغة حسابه)، الفريق بيكمّل الباقي وقت الموافقة. بيحل محل `LocalizedText` jsonb |
| الملفات والميديا | موديول Files جديد صغير (أو SharedKernel.Infrastructure) | تنفيذ `IFileStorage` (local في التطوير، S3-compatible بعدين)، `MediaItem(FileKey, Kind = Image/Panorama360, SortOrder)` | رفع، أنواع وأحجام مسموحة، روابط عامة. Panorama360 مرفوض إلا لو `Store.Allows360Media`. مفيش viewer |
| الإعدادات | SharedKernel.Infrastructure (schema `settings`) | `SystemSetting(Key, Value, UpdatedBy, UpdatedAt)` + cache قصير + audit | رقم WhatsApp للفريق، قالب الرسالة، اللغات المفعلة، مزود أسعار الصرف |
| الأحداث بين الموديولات | SharedKernel.Infrastructure | Outbox لكل DbContext + dispatcher (نفس فكرة NotificationCenter) + `IIntegrationEventHandler<T>` | Stores تبلّغ Listings بتغيير الحالة والقدرات والعملة؛ Reviews تبلّغ Stores بالتقييم. مفيش مودويل بيقرا جدول غيره |

**الاستثناء الوحيد من الأحداث:** "إيقاف الكل" (حساب + متجر) لازم يتغير مع بعض (القرار 3). الاتنين على نفس الداتابيز، فهنعمل helper بيفتح Transaction واحدة على connection مشتركة بين `AccountsDbContext` و `StoresDbContext`. ده بيربط الموديولين بنفس الداتابيز، ومقبول طول ما احنا monolith (مكتوب في المخاطر).

**مين بيستخدم الموافقة:** Store profile edits، `ProductListing`، `ProductOffer`، والـ posts لما نعرف هي إيه (Q18). الـ Reviews مش بتحتاج موافقة، الفريق بس بيشيلها.

## (ج) نموذج البيانات

كل جدول aggregate عليه `xmin` كـ Version (ADR-0011)، ومفيش أعمدة لغة ثابتة.

| الجدول | الأعمدة المهمة | القيود |
| --- | --- | --- |
| `identity.users` | Id, AccountType (Customer / Merchant / Staff), Email, Name, Language, Status, SuspendedReason, SuspendedBy, SuspendedAt | Email unique. أعمدة المتجر والأنشطة بتتشال من هنا |
| `identity.staff_permissions` | UserId, Permission | (UserId, Permission) unique |
| `stores.store_categories` | Id, Slug, AllowsDirectContact, DefaultCapabilities (int flags) | Slug unique |
| `stores.stores` | Id, StoreNumber, CategoryId, Status (Draft/Active/Suspended/Closed), Currency, Lat, Lng, Address, Allows360Media, Capabilities (flags), SourceLanguage, Approval (owned), RatingCount, RatingSum, ContactPhone (لو الفئة بتسمح بس) | StoreNumber من sequence |
| `stores.store_translations` | StoreId, Language, Field (name/description), Value, IsPending | (StoreId, Language, Field, IsPending) unique |
| `stores.store_pending_edits` | StoreId, Payload (jsonb), SubmittedBy, SubmittedAt | واحدة لكل متجر؛ تعتمد على Q4 |
| `stores.store_media` | StoreId, FileKey, Kind, Role (Logo/Gallery), SortOrder | — |
| `stores.store_status_log` | StoreId, From, To, Reason, ActorId, At | append-only |
| `stores.store_memberships` | UserId, StoreId, Role (Owner)، LinkedBy, LinkedAt | UserId unique (تاجر = متجر واحد)؛ partial unique على StoreId where Role=Owner |
| `listings.product_categories` | Id, ParentId, Slug + ترجمات | Slug unique |
| `listings.listings` | Id, StoreId, Type (Product…), SourceLanguage, Approval (owned), CreatedAt | index (StoreId, Type) |
| `listings.listing_translations` / `listing_media` | زي المتجر | — |
| `listings.product_listings` | ListingId (PK/FK), PriceAmount, Currency, StockQuantity, CategoryId | CHECK Stock >= 0؛ Price > 0 |
| `listings.product_offers` | Id, ListingId, Kind (Percent/Fixed), Value, StartsAt, EndsAt, Approval | CHECK Percent 1–99؛ Fixed < Price بيتشيك في الدومين |
| `listings.store_projection` | StoreId, Status, Capabilities, Currency, Allows360Media | بتتحدث من الأحداث بس |
| `reviews.reviews` | Id, TargetType, TargetId, CustomerId, Rating (1–5), Text, RemovedAt, RemovedBy, RemovedReason | (TargetType, TargetId, CustomerId) unique |
| `commerce.carts` | Id, CustomerId, CartType (Physical) | (CustomerId, CartType) unique |
| `commerce.cart_lines` | CartId, ListingId, StoreId, Quantity, UnitPriceSeen, Currency | (CartId, ListingId) unique؛ Quantity > 0 |
| `commerce.order_requests` | Id, Number (sequence)، CheckoutId، CustomerId + snapshot (اسم، تليفون)، StoreId + اسم snapshot، Currency, Subtotal, Discount, Total, EstimateCurrency, EstimateTotal, RateAt, Status, IdempotencyKey | Number unique؛ (CustomerId, IdempotencyKey) unique |
| `commerce.order_request_lines` | OrderRequestId, ListingId, NameSnapshot, UnitPrice, DiscountPerUnit, Quantity, LineTotal | — |
| `commerce.order_status_log` | OrderRequestId, From, To, ActorId, Note, At | append-only |
| `settings.system_settings` | Key, Value, UpdatedBy, UpdatedAt | Key PK |
| `*.outbox_messages` | لكل schema | — |

**الـ Migration من الوضع الحالي:** مفيش داتا production، فهنشيل جداول المتجر والأنشطة من Identity في migration واحدة ونعمل `InitialStores` جديدة. الـ `activity_types` القديمة بتتحول لـ `store_categories` + capabilities (Q16).

## الفلوس والعروض والسلة وطلب الشراء

**الفلوس (القرار 10):** السعر محفوظ `Money(Amount, Currency)` بعملة المتجر، والدفع دايمًا بيها. التقدير بعملة العميل بيجي من `IExchangeRates` (contract في SharedKernel، تنفيذ في Infrastructure) مع cache (مثلاً ساعة). لو المزود واقع: بنرجع السعر الأصلي من غير تقدير، وعمرنا ما نوقف الشراء. التقدير بيتحفظ snapshot في الطلب للعرض بس.

**العروض (القرار 11):** `ProductOffer` ليه موافقة لوحده. والعرض Pending، المنتج بيفضل ظاهر بسعره الكامل. السعر الفعلي = السعر − الخصم لو العرض Approved والوقت جوه الفترة. التقريب لأقرب وحدة صغرى للعملة، ومفيش سعر بعد الخصم أقل من أو يساوي صفر. قسم "العروض" = query على العروض الفعالة، مش جدول.

**السلة (القرار 12):** `Cart` بنوع `Physical`، سلة واحدة لكل عميل لكل نوع. ممكن تجمع منتجات من كذا متجر. كل سطر بيحفظ السعر اللي العميل شافه عشان نقدر نقوله "السعر اتغير". السلة مش بتحجز مخزون.

**الـ Checkout (القرار 13):**

1. العميل بيبعت `POST /api/checkout` بـ `Idempotency-Key`.
2. في Transaction واحدة: نتأكد من كل سطر (ظاهر، المتجر Active، المخزون كفاية، السعر الحالي). لو حاجة اتغيرت نرجع 409 بالتفاصيل وماننشئش حاجة.
3. ننشئ طلب لكل متجر (مقترح Q5)، رقم من sequence، snapshot للأسماء والأسعار والخصومات.
4. المخزون: حسب Q2. لو "حجز عند الطلب": `AtomicUpdate` بشرط `Stock >= qty`، ولو صفر صفوف اتأثرت → 409.
5. نفضّي السلة من السطور اللي اتطلبت.
6. نرجع الأرقام + رابط `https://wa.me/<الرقم من الإعدادات>?text=<قالب بلغة العميل: الاسم، أرقام الطلبات، عايز يدفع>` والتطبيق بيفتحه.

&#91;embedded content: حالات طلب الشراء · الفريق بيغيرها يدوي\]

مفيش أنواع طلبات تانية ولا مرتجعات في v1. التاجر بيشوف طلبات متجره (Q7).

## (د) الـ Endpoints للوحتين والتطبيق

تلات مجموعات، كل واحدة بسياسة واحدة على مستوى الـ group: `/api/admin` (Staff + صلاحية)، `/api/merchant` (سياسة Merchant: مرتبط بمتجر، والحساب مش موقوف، وإلا `STR.Merchant.NotVerified` أو `STR.Merchant.Suspended`)، و `/api` عام أو للعميل. كل قائمة فيها paging + filter + sort، وكل تعديل بيقبل `If-Match` (Version) عشان الـ 409.

**لوحة الفريق — `/api/admin`**

| المجال | Endpoints | الصلاحية |
| --- | --- | --- |
| المستخدمين | `GET users` (بحث بالنوع/الحالة)، `GET users/{id}`، `POST users/{id}/suspend` · `restore` · `close` | users.manage |
| فريق العمل | `POST staff`، `PUT staff/{id}/permissions` | staff.manage |
| فئات المتاجر | `GET/POST/PUT store-categories` (ترجمات، AllowsDirectContact، القدرات الافتراضية) | catalog.manage |
| المتاجر | `POST stores` (Draft)، `GET stores`، `GET stores/{id}`، `PUT stores/{id}`، `PUT stores/{id}/capabilities`، `PUT stores/{id}/flags` (360)، `POST stores/{id}/activate` · `suspend` · `restore` · `close`، `GET stores/{id}/status-log` | stores.manage |
| الربط | `POST stores/{id}/owner` (UserId)، `DELETE stores/{id}/owner`، `GET merchants?unlinked=true` | stores.manage |
| إيقاف الكل | `POST stores/{id}/suspend-all` · `restore-all` (الحساب + المتجر في transaction واحدة) | stores.manage |
| طابور المراجعة | \`GET moderation?type=store-profile | product |
| فئات المنتجات | `GET/POST/PUT product-categories` | catalog.manage |
| التقييمات | `GET reviews?storeId=`، `POST reviews/{id}/remove` (سبب) | moderation |
| طلبات الشراء | `GET order-requests` (حالة، متجر، تاريخ، رقم)، `GET order-requests/{id}`، `POST order-requests/{id}/status` (الحالة الجديدة + ملاحظة) | orders.manage |
| الإعدادات | `GET/PUT settings/{key}` (رقم WhatsApp، القالب، اللغات) | settings.manage |
| الملخص | `GET dashboard/summary` (طوابير المراجعة، طلبات Requested، متاجر موقوفة) | أي staff |

**لوحة التاجر — `/api/merchant`** (المتجر دايمًا من الربط، عمره ما بييجي من الـ URL)

| المجال | Endpoints |
| --- | --- |
| الحالة | `GET me` (التحقق، المتجر، القدرات، حالة المراجعة) — ده الوحيد اللي بيشتغل قبل الربط |
| ملف المتجر | `GET store`، `PUT store/profile` (بلغة الحساب ← Pending)، `POST/DELETE store/media` |
| المنتجات | `GET products` (بالحالة)، `POST products`، `GET/PUT products/{id}`، `PUT products/{id}/stock`، `POST/DELETE products/{id}/media`، `DELETE products/{id}` (archive) |
| العروض | `POST products/{id}/offers`، `PUT/DELETE offers/{id}` |
| التقييمات | `GET reviews` (قراءة بس) |
| الطلبات | `GET order-requests`، `GET order-requests/{id}` (قراءة بس، Q7) |
| الملخص | `GET dashboard/summary` (منتجات بحالاتها، طلبات، تقييم) |

**التطبيق — `/api`**

| المجال | Endpoints |
| --- | --- |
| التسجيل | `POST auth/register/merchant` (Q1) + الموجود للعملاء |
| التصفح (ضيف) | `GET store-categories`، `GET stores` (فئة، موقع، بحث)، `GET stores/{id}`، `GET stores/{id}/products`، `GET products` (بحث، فئة)، `GET products/{id}`، `GET offers` — كله بـ `?currency=` للتقدير و `Accept-Language` |
| التقييمات | `GET stores/{id}/reviews`، `POST/PUT/DELETE stores/{id}/reviews/mine` |
| السلة | `GET cart`، `POST cart/lines`، `PUT/DELETE cart/lines/{listingId}` |
| الشراء | `POST checkout` (Idempotency-Key) ← الطلبات + رابط WhatsApp، `GET my/order-requests`، `GET my/order-requests/{id}` |

العقد للـ React: OpenAPI بيتصدّر في الـ build (S2) والفرونت بيولّد منه الـ client. الأخطاء بنفس شكل الـ ProblemDetails والكود من الـ catalog.

## (هـ) الشرائح بالترتيب والاختبارات

كل شريحة: request في kmg من R0 لـ R10، فرع feature من develop، migration خاصة بيها (لو محتاجة)، اختبارات، تحديث docs، merge `--no-ff`. مفيش شريحة بتسيب الـ API مكسور أو endpoint بيرجع 500.

&#91;embedded content: ترتيب الشرائح · كل شريحة build + tests + merge لوحدها\]

| # | الشريحة | المحتوى | الاختبارات المطلوبة |
| --- | --- | --- | --- |
| S0 | المتطلبات | C1 migrations، format، vulnerable scan، CI (L2)، تنظيف الجداول (H4) | CI أخضر، `database update` مرتين على قاعدة فاضية، مفيش pending model changes |
| S1 | دخول الفريق | `AccountType.Staff`، صلاحيات، `RequirePermission`، أول admin من seed بالـ config (من غير أسرار في الريبو) | Staff من غير صلاحية → 403، عميل على `/api/admin` → 403، architecture test إن كل endpoint في admin عليه صلاحية |
| S2 | الأنوية المشتركة | Outbox + dispatcher، Settings، نمط الترجمات، `ApprovalState`، helper الـ transaction المشتركة، تصدير OpenAPI | Unit للموافقة (تعديل → Pending، موافقة بـ Version قديم → 409)، outbox بيوصل مرة واحدة حتى مع retry، 20 تعديل متوازي للإعدادات |
| S3 | إعادة تشكيل Identity | تسجيل التاجر، شيل Store و activities من Identity، إيقاف/إرجاع المستخدم بسبب وفاعل + إنهاء الجلسات، الـ policy بتاعة التاجر (stub بيرجع NotVerified) | تاجر جديد → كل `/api/merchant` بيرجع `STR.Merchant.NotVerified` إلا `GET me`، المستخدم الموقوف مايقدرش يعمل refresh |
| S4 | الملفات | `IFileStorage` local، رفع مع فحص النوع والحجم، `MediaKind` | نوع غلط → 400، Panorama360 لمتجر من غير العلم → مرفوض |
| S5 | المتاجر | الفئات، Store Draft من الفريق، الربط، القدرات، العملة، 360، الحالات، endpoints الـ admin والـ merchant والعامة | ربط تاجر بمتجرين أو متجر بمالكين → 409 (20 متوازي)، `CanPublish` لكل قدرة، Draft مش ظاهر للعامة |
| S6 | موافقة الملف والإيقاف | تعديل الملف → Pending، طابور المراجعة، إضافة الترجمات، suspend/restore/close، suspend-all | Suspend-all ذرّي (لو جزء فشل مفيش حاجة اتغيرت)، Closed مش بيرجع، موافقة على نسخة قديمة → 409 |
| S7 | التقييمات | Review عام، واحد لكل عميل لكل متجر، إزالة من الفريق، ملخص التقييم atomic | 20 تقييم متوازي → العدد والمجموع صح، تقييم تاني من نفس العميل → 409 |
| S8 | المنتجات | فئات المنتجات، CRUD للتاجر، موافقة + ترجمات، سياسة القدرة، المخزون، الـ projection من أحداث Stores | منتج لمتجر من غير Products → `LST.Capability.NotAllowed`، تعديل منتج Approved يخفيه، إيقاف المتجر يخفي منتجاته |
| S9 | التصفح والعملة | بحث وفلترة (مع normalization للعربي)، `IExchangeRates` + cache | المزود واقع → السعر من غير تقدير و 200، الكاش بيمنع النداءات المتكررة |
| S10 | العروض | Offer بموافقة، السعر الفعلي، قسم العروض | العرض Pending مايأثرش على السعر، فترة منتهية، Fixed > السعر مرفوض، التقريب |
| S11 | السلة | السلة والسطور، السعر اللي اتشاف، التحقق عند العرض | منتج اتخفى أو اتغير سعره → السطر بيتعلّم، كمية أكبر من المخزون |
| S12 | طلبات الشراء | Checkout، الترقيم، snapshot، المخزون (Q2)، WhatsApp، حالات الفريق، عرض التاجر والعميل، الملخصات | 20 checkout متوازي على آخر قطعة → واحد بس ينجح، نفس الـ Idempotency-Key مرتين → نفس الطلب، الأرقام unique، انتقال حالة غلط → 409، snapshot مايتغيرش لما السعر يتغير |

كل شريحة كمان: architecture tests للحدود (مفيش موديول بيرجع لـ DbContext غيره)، error catalog محدّث، وصفحة في `docs/build`.

## (و) المخاطر والتناقضات والحالات الطرفية

**تناقضات مع القرارات أو مع الموجود**

| # | المشكلة | الاقتراح |
| --- | --- | --- |
| T1 | القرار 7 (أي تعديل → Pending ويختفي) مع تعديل المخزون: كل بيعة يدوية هتخفي المنتج | المخزون (وغالبًا السعر) يتعدّل من غير موافقة — Q3 |
| T2 | تعديل ملف المتجر يرجّعه Pending: لو المتجر نفسه اختفى، كل منتجاته تختفي | نحفظ التعديل كـ pending edit والنسخة المعتمدة تفضل ظاهرة — Q4 |
| T3 | القرار 4 "اللغات مش أعمدة" مع `LanguageCode` enum و `LocalizedText` jsonb الموجودين | جداول ترجمات + لغات من الإعدادات — Q12 |
| T4 | ADR-0009 (Store = User بـ TPT) بيتعارض مع القرار 1 | ADR جديد يحل محله في S3 |
| T5 | ملفات المشروع بتذكر WooCommerce / WC Vendors كمصدر داتا وقاعدة "مفيش داتابيز مكررة" | الخطة دي بتفترض إن SouqSharm هو مصدر الحقيقة؛ أي import من Woo يبقى سكريبت لمرة واحدة بعدين |
| T6 | "posts" في القرار 7 مالهاش تعريف في أي قرار تاني | Q18 |

**التزامن والسباقات**

- **آخر قطعة في المخزون:** خصم بـ `AtomicUpdate` بشرط `Stock >= qty`؛ صفر صفوف = 409. اختبار 20 متوازي.
- **موافقة على نسخة قديمة:** الموافقة بتحمل Version؛ تعديل التاجر بعد فتح الفريق للصفحة → 409 والفريق يعيد التحميل.
- **فريقين بيوافقوا على نفس الحاجة:** نفس آلية Version؛ واحد بس ينجح.
- **الربط:** unique على UserId وعلى (StoreId, Owner)؛ تكرار → `GEN.Duplicate` 409.
- **ملخص التقييم:** `RatingCount/RatingSum` بتتحدث atomic مش read-modify-write.
- **أرقام الطلبات:** sequence في Postgres، مش MAX+1.
- **Checkout مكرر (ضغطتين أو retry):** Idempotency-Key unique لكل عميل يرجّع نفس النتيجة.
- **تغيير حالة الطلب من اتنين في نفس الوقت:** Version + قواعد الانتقال.

**المخزون والأسعار**

- لو مفيش حجز (Q2)، طلبات Requested كتير على نفس القطعة = بيع زيادة، والفريق هيكتشف ده على WhatsApp.
- لو فيه حجز، طلبات Requested اللي العميل مابعتش فيها على WhatsApp هتحجز المخزون للأبد → محتاج انتهاء (Q9).
- السعر أو العرض بيتغير بين السلة والـ Checkout: الـ Checkout بيتحقق ويرجّع 409 بالفرق، والـ snapshot بعد الإنشاء مابيتغيرش.
- العرض ينتهي بين عرض الصفحة والـ Checkout: السعر الفعلي بيتحسب وقت الـ Checkout.
- عملات مختلفة في نفس السلة: كل طلب بعملة متجره؛ مفيش إجمالي واحد بعملة واحدة غير التقدير.
- تغيير عملة المتجر بعد ما يبقى عنده منتجات (Q13).
- التقريب: الخصم النسبي بيتقرّب لأقرب وحدة صغرى؛ الخصم الثابت لازم أقل من السعر.

**أثر الإيقاف والإغلاق**

- متجر Suspended: منتجاته تختفي (عن طريق الـ projection)، سطوره في السلال تتعلّم ومايتعملهاش checkout، طلباته المفتوحة تكمل مع الفريق (Q17).
- تاجر Suspended: الجلسات بتنتهي، الـ refresh مرفوض، الـ policy بترجع `STR.Merchant.Suspended`.
- عميل Suspended: مايقدرش يعمل checkout أو تقييم؛ تقييماته الموجودة تفضل (أو تتخفي؟ ضمن Q10).
- متجر Closed: نهائي، الداتا محفوظة، مش ظاهر. طلب حذف بيانات شخصية (لو جه) محتاج سياسة منفصلة.
- شيل قدرة من متجر: منتجات النوع ده تختفي من غير ما تتمسح، ولو رجعت القدرة ترجع بحالة موافقتها.
- قفل علم الـ 360: صور الـ 360 الموجودة تختفي من العرض من غير ما تتمسح.
- "إيقاف الكل" بيربط Identity و Stores بنفس الداتابيز؛ مقبول في monolith ومكتوب في ADR.

**الـ Migrations**

- C1 لسه مش مقفول؛ لو اتعمل دلوقتي، S3 هتعمل migration تشيل جداول المتجر من Identity. مفيش داتا production فده آمن (Q11).
- تحويل `LocalizedText` jsonb لجداول ترجمات: مفيش داتا حقيقية، فهنعمله في نفس الشريحة.
- كل schema جديد بـ migration أولى خاصة بيه، و `has-pending-model-changes` في الـ CI لكل context.

**مخاطر تانية**

- **تسجيل التجار:** أي حد يقدر يسجل تاجر؛ مفيش ضرر لأن كله مقفول لحد الربط، بس محتاج rate limit.
- **حسابات الفريق:** صلاحيات قوية (إيقاف، موافقة)؛ اقتراح MFA لاحقًا وكل عملية في الـ audit.
- **WhatsApp:** طلبات بتفضل Requested لأن العميل ماكملش؛ عميل من غير WhatsApp؛ طول الرسالة لو طلبات كتير (نحط الأرقام بس).
- **التقييمات من غير شراء:** سهل التلاعب؛ v1 بيعتمد على إزالة الفريق (Q10).
- **البحث بالعربي:** همزات وتاء مربوطة؛ نحتاج normalization من البداية.
- **الأحداث eventual:** بعد إيقاف متجر، منتجاته ممكن تفضل ظاهرة ثواني لحد ما الـ outbox يوصل. لو مش مقبول، الـ projection تتحدث في نفس الـ transaction (نفس الداتابيز).

## أسئلة محتاجة قرار منك

لكل سؤال فيه اقتراح؛ لو موافق قول "موافق على الاقتراحات" وعدّل اللي مش موافق عليه بس. **Q2 لـ Q5 بيأثروا على التصميم نفسه.**

| # | السؤال | الاقتراح |
| --- | --- | --- |
| Q1 | تسجيل التاجر: باسورد + تأكيد إيميل؟ تليفون مطلوب؟ | باسورد + تأكيد إيميل بـ OTP، التليفون اختياري |
| **Q2** | المخزون: بيتحجز أو بيتخصم إمتى؟ | يتخصم عند Requested ويرجع عند Cancelled، مع انتهاء تلقائي (Q9) |
| **Q3** | تعديل المخزون والسعر بيرجّع المنتج Pending؟ | المخزون لا. السعر لا (بيتسجل في الـ log). الاسم والوصف والصور والفئة أيوه |
| **Q4** | تعديل ملف المتجر بيخفي المتجر؟ | لا: النسخة المعتمدة تفضل ظاهرة لحد ما التعديل يتوافق عليه |
| **Q5** | طلب لكل متجر ولا طلب واحد للـ checkout كله؟ | طلب لكل متجر (عملة وحالة لكل واحد)، مجمّعين بـ CheckoutId في رسالة WhatsApp واحدة |
| Q6 | عملة التقدير؟ | العميل يختار (EGP/USD/EUR/RUB)، الافتراضي حسب لغة التطبيق |
| Q7 | التاجر بيشوف طلباته بس ولا بيغير حالتها؟ | قراءة بس في v1 |
| Q8 | انتقالات الحالة؟ والعميل يقدر يلغي؟ | للأمام بس، والإلغاء قبل Shipped، من الفريق بس |
| Q9 | انتهاء الطلبات اللي فضلت Requested؟ | تتلغي تلقائي بعد 48 ساعة (إعداد) وترجّع المخزون |
| Q10 | التقييم: لازم شراء؟ يتعدل؟ الإزالة بتمنع تقييم جديد؟ | مش لازم شراء في v1، يتعدل، الإزالة بتمنع تقييم جديد لنفس المتجر |
| Q11 | توقيت C1 مع شيل المتجر من Identity؟ | C1 دلوقتي زي ما هو، وS3 تعمل migration تشيل الجداول |
| Q12 | اللغات enum ولا من الداتا؟ | من الإعدادات؛ enum يتشال |
| Q13 | عملة المتجر تتغير بعد وجود منتجات؟ | لا، إلا لو مفيش منتجات |
| Q14 | المنتج اللي خلص مخزونه يظهر؟ | يظهر بعلامة "غير متوفر" ومايتضافش للسلة |
| Q15 | أكتر من عرض فعّال للمنتج؟ | عرض واحد فعّال في نفس الوقت |
| Q16 | الـ industry والـ category نفس المفهوم؟ وفئات المتاجر منفصلة عن فئات المنتجات؟ | أيوه نفس المفهوم (store category بقدرات افتراضية)، ومنفصلة عن فئات المنتجات |
| Q17 | متجر اتوقف: طلباته المفتوحة وسلاله؟ | الطلبات تكمل مع الفريق، السطور في السلال تتعلّم ومايتعملهاش checkout |
| Q18 | "posts" في القرار 7 يعني إيه؟ | خارج v1 لحد ما يتعرّف |
| Q19 | التواصل المباشر: إيه الحقول ومين بيدخلها؟ | رقم + عنوان، الفريق بس بيدخلهم، للفئات اللي عليها AllowsDirectContact |

بعد ردك هحدّث الخطة، وبعد الموافقة نبدأ بـ S0.
