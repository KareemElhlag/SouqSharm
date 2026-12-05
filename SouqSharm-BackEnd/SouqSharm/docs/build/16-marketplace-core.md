# 16 — نواة السوق: Users و Listings و Offers و Reviews و Commerce

> الطلب: `.kmg/requests/20261202-2147-marketplace-core-in-one-run-on-feature-m` (موقوف عند R2: الـ verify والـ certify بعد ما تطلب التشغيل).
> الفرع: `feature/marketplace-core` فوق `feature/stores-domain`. commit لكل جزء. الاختبارات اتكتبت ومتشغلتش.
> التنظيف وتطبيق القرارات: `feature/marketplace-cleanup` فوقه (القسم الأخير تحت).

## الموديولات
| الموديول | المشاريع | الـ schema |
|---|---|---|
| Identity (تعديل) | Domain + Application + **Contracts** + Infrastructure | `identity` (+ `merchants`، وأعمدة الإيقاف في `users`) |
| Stores | Domain + **Contracts** + **Application** + **Infrastructure** | `stores` |
| Listings | Domain + Contracts + Application + Infrastructure | `listings` |
| Reviews | Domain + Application + Infrastructure | `reviews` |
| Commerce | Domain + Application + Infrastructure | `commerce` |

التواصل بين الموديولات عن طريق الـ Contracts بس (`IAccountDirectory`، `IAccountSuspension`، `IStoreDirectory`، `IListingCatalog`، `IStockReservations`، `IProductDirectory`)، و `IExchangeRates` في `SharedServices.Contracts` (موجود بس محدش بيستخدمه لحد ما نختار مزود). الـ Architecture tests بتمنع أي حاجة غير كده.

## 1) Users
- `AccountType.Merchant` + `Merchant : User` (جدول `identity.merchants`) + `RegisterMerchantCommand` (`POST register/merchant`). الإيميل أو التليفون، واحد على الأقل (`ID.Registration.ContactRequired`، و `ck_users_email_or_phone` في الداتابيز). المتجر القديم في Identity (`Store : User`) اتشال.
- `User.Suspend(reason, actor)` / `Reactivate(actor)`: السبب إجباري، ومين وإمتى بيتسجلوا، والـ security stamp بيتغير، وكل الجلسات بتتقفل (`AccountSuspension`).
- الربط: `LinkStoreOwnerCommand` (الفريق، بعد اشتراك التاجر): حساب Merchant نشط، ولو ليه إيميل لازم يكون متأكد (التاجر اللي بالتليفون بس الفريق بيتأكد منه وقت الربط)، وتاجر واحد لمتجر واحد (unique index على `user_id`، ومالك واحد للمتجر).
- إيقاف الكل: `SuspendStoreAndOwnerCommand` / `RestoreStoreAndOwnerCommand`. تغيير المتجر بيتحفظ جوه transaction بتاعة Stores، والحساب بيتوقف قبل الـ commit. لو خطوة الحساب فشلت، المتجر بيرجع (rollback). ولو الـ commit فشل بعد ما الحساب اتوقف، الحساب بيرجع تاني (compensation).

## 2) Products
- `Product`: نصوص بلغة التاجر + مميزات، وسعر بعملة المتجر، وباركود GTIN بالـ check digit، و SKU، وألوان ومقاسات بمخزون لكل واحد، و Extras بسعر إضافي، وصور (الـ 360 بعلم المتجر). المخزون الكلي بيتحسب.
- أي تعديل في المحتوى على منتج متوافق عليه بيرجّعه Pending ويخفيه. المخزون لأ (Q3).
- `UpdateStockCommand` هو الـ command الوحيد للمخزون (يدوي، أو ملف CSV `sku,quantity`، أو `IInventorySource`): كل السطور أو ولا سطر، ومبيقلش عن صفر، وكل تغيير بيتكتب في `stock_movements`. الطلبات بتستخدم `IStockReservations` وبتقفل صف المنتج (row lock).
- موافقة الفريق بتاخد الـ Version اللي الفريق شافه، وأي اختلاف يرجع 409.

## 3) Offers
`ProductOffer`: نسبة 1–99 أو مبلغ ثابت أقل من السعر، وليه فترة وموافقة لوحده. عرض واحد مفتوح للمنتج في نفس الفترة. التقريب على عملة المتجر. قسم العروض query (`ListActiveOffersQuery`). الكوبونات مؤجلة.

## 4) Reviews
تقييم من 1 لـ 5 + تعليق اختياري على متجر أو منتج، واحد لكل عميل. صاحبه يعدّله أو يسحبه، والفريق يشيله بسبب، والتقييم اللي اتشال بيمنع تقييم جديد من نفس العميل (Q10). الملخص (count/sum) بيتحدث بـ upsert ذرّي. التعليق جوه التقييم كفاية، ومفيش رد من التاجر.

صور المتجر (في Stores): Logo و Cover و Gallery، وكل صورة محتاجة موافقة الفريق قبل ما تظهر (`ApproveStoreMediaCommand` / `RejectStoreMediaCommand`). تعديل صورة متوافق عليها (`UpdateStoreMediaCommand`) بيرجّعها Pending. اللوجو أو الكافر الجديد بيستنى والقديم المتوافق عليه بيفضل ظاهر لحد الموافقة، وبعدها القديم بيتشال. الـ 360 بعلم المتجر وبيختفي (من غير ما يتمسح) لو العلم اتقفل. مفيش viewer.

## 5) Commerce
- السلة: سلة منتجات فعلية واحدة لكل عميل، فيها منتجات من أكتر من متجر، وكل سطر بيحفظ السعر اللي العميل شافه.
- الـ Checkout (Idempotency-Key): لو سعر أو توفر اتغير، الطلب بيترفض والسلة بتتحدث بالأسعار الجديدة. غير كده: طلب لكل متجر (Q5)، وخصم المخزون (Q2)، وتفضية السلة، ورابط `wa.me` بالأرقام.
- الحالات: Requested → Contacted → Paid → Shipped → Delivered. ينفع تتخطى خطوة لقدام، والإلغاء قبل Shipped بسبب وبيرجّع المخزون. الطلبات اللي فضلت Requested أكتر من 48 ساعة بتتلغي تلقائي (Q9).
- العملة: الدفع والعرض بعملة المتجر بس. التقدير بعملة العميل مقفول لحد ما نختار مزود أسعار (`IExchangeRates` موجود من غير تنفيذ).

## 6) EF
`MapMoney` / `MapApproval` (complex properties)، والنصوص `jsonb` (نفس الـ convention الموجود)، والـ sequences: `stores.store_number_seq` و `commerce.order_number_seq`. كل موديول ليه `AddXModule(configuration)`. لسه متربطوش بالـ host ومفيش migrations.

## الباقي
- ~~Controllers و Endpoints، وتسجيل الموديولات في الـ host~~: اتعمل في [18](18-marketplace-endpoints.md) (ما عدا Commerce).
- الـ migrations: بعد ما `feature/initial-migrations` يتدمج.
- مزود أسعار الصرف (وبعده نرجّع التقدير)، ومخزن الإعدادات (S2)، والـ outbox.
- ~~Endpoints مراجعة صور المتجر للفريق~~: اتعمل في [18](18-marketplace-endpoints.md)، والتخزين في [17](17-object-storage.md).
- Endpoints الـ Commerce (السلة والطلبات) وتسجيله في الـ host.

## 7) تطبيق القرارات (`feature/marketplace-cleanup`)
| # | القرار | اللي اتعمل |
|---|---|---|
| 1 | تليفون التاجر اختياري، وإيميل أو تليفون واحد على الأقل | `User` بقى `Email?`/`PhoneNumber?`، و `Merchant.Register` بيرجع `Result`، والـ validator بيطلب واحد منهم، و OTP الإيميل بيتبعت بس لو فيه إيميل (`ID.Otp.NoDestination` لو مفيش مكان يتبعت له). شرط الربط: الإيميل لازم يكون متأكد لو موجود بس. |
| 2 | شيل المتجر القديم من Identity | اتشال `Store : User` و `RegisterStore` والأنشطة و `StoreNumber`/`ActivityCode` والـ events والـ mapping و `ICurrentBusiness` و claim `store_number`. `POST register/store` بقى `POST register/merchant`، و `AuthPolicies.Store` بقى `AuthPolicies.Merchant`. كتالوج Identity 2.0.0. ADR-0009 اتلغى بـ ADR-0012. الـ migrations متلمستش. |
| 3 | اللغات من الإعدادات | `LanguageCode` بقى قيمة (كود ISO) بدل enum، و `ISupportedLanguages` بيقرا `Platform:Languages` (الافتراضي `ar`،`en`،`ru`). الموافقة على المتجر والمنتج بتطلب كل اللغات المفعلة، والتسجيل والفريق والفئات بيقبلوا المفعلة بس. الترجمات فضلت `jsonb`. اتشال `SK.LocalizedText.UnsupportedLanguage` (كتالوج SharedKernel 2.0.0). |
| 4 | صور المتجر بموافقة | زي ما فوق في Reviews/صور المتجر. |
| 5 | التعليقات | مفيش تغيير: التعليق جوه التقييم كفاية. |
| 6 | أسعار الصرف | التقدير اتقفل: اتشال `EstimateCurrency` والـ Estimate من السلة والـ Checkout والطلب، و `NoExchangeRates`، و `COM.Checkout.CurrencyUnsupported` (كتالوج Commerce 2.0.0). `IExchangeRates` فضل. |
| 7 | الـ placeholders القديمة | اتشال `NoOffersPricing` وتعليقات "no estimate" و "photos go live without approval". |

