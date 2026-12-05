# 16 — نواة السوق: Users و Listings و Offers و Reviews و Commerce

> الطلب: `.kmg/requests/20261202-2147-marketplace-core-in-one-run-on-feature-m` (موقوف عند R2: الـ verify والـ certify بعد ما تطلب التشغيل).
> الفرع: `feature/marketplace-core` فوق `feature/stores-domain`. commit لكل جزء. الاختبارات اتكتبت ومتشغلتش.

## الموديولات
| الموديول | المشاريع | الـ schema |
|---|---|---|
| Identity (تعديل) | Domain + Application + **Contracts** + Infrastructure | `identity` (+ `merchants`، وأعمدة الإيقاف في `users`) |
| Stores | Domain + **Contracts** + **Application** + **Infrastructure** | `stores` |
| Listings | Domain + Contracts + Application + Infrastructure | `listings` |
| Reviews | Domain + Application + Infrastructure | `reviews` |
| Commerce | Domain + Application + Infrastructure | `commerce` |

التواصل بين الموديولات عن طريق الـ Contracts بس (`IAccountDirectory`، `IAccountSuspension`، `IStoreDirectory`، `IListingCatalog`، `IStockReservations`، `IProductDirectory`)، و `IExchangeRates` في `SharedServices.Contracts`. الـ Architecture tests بتمنع أي حاجة غير كده.

## 1) Users
- `AccountType.Merchant` + `Merchant : User` (جدول `identity.merchants`) + `RegisterMerchantCommand`.
- `User.Suspend(reason, actor)` / `Reactivate(actor)`: السبب إجباري، ومين وإمتى بيتسجلوا، والـ security stamp بيتغير، وكل الجلسات بتتقفل (`AccountSuspension`).
- الربط: `LinkStoreOwnerCommand` (الفريق، بعد اشتراك التاجر): حساب Merchant نشط ومتأكد، وتاجر واحد لمتجر واحد (unique index على `user_id`، ومالك واحد للمتجر).
- إيقاف الكل: `SuspendStoreAndOwnerCommand` / `RestoreStoreAndOwnerCommand`. تغيير المتجر بيتحفظ جوه transaction بتاعة Stores، والحساب بيتوقف قبل الـ commit. لو خطوة الحساب فشلت، المتجر بيرجع (rollback). ولو الـ commit فشل بعد ما الحساب اتوقف، الحساب بيرجع تاني (compensation).

## 2) Products
- `Product`: نصوص بلغة التاجر + مميزات، وسعر بعملة المتجر، وباركود GTIN بالـ check digit، و SKU، وألوان ومقاسات بمخزون لكل واحد، و Extras بسعر إضافي، وصور (الـ 360 بعلم المتجر). المخزون الكلي بيتحسب.
- أي تعديل في المحتوى على منتج متوافق عليه بيرجّعه Pending ويخفيه. المخزون لأ (Q3).
- `UpdateStockCommand` هو الـ command الوحيد للمخزون (يدوي، أو ملف CSV `sku,quantity`، أو `IInventorySource`): كل السطور أو ولا سطر، ومبيقلش عن صفر، وكل تغيير بيتكتب في `stock_movements`. الطلبات بتستخدم `IStockReservations` وبتقفل صف المنتج (row lock).
- موافقة الفريق بتاخد الـ Version اللي الفريق شافه، وأي اختلاف يرجع 409.

## 3) Offers
`ProductOffer`: نسبة 1–99 أو مبلغ ثابت أقل من السعر، وليه فترة وموافقة لوحده. عرض واحد مفتوح للمنتج في نفس الفترة. التقريب على عملة المتجر. قسم العروض query (`ListActiveOffersQuery`). الكوبونات مؤجلة.

## 4) Reviews
تقييم من 1 لـ 5 + تعليق اختياري على متجر أو منتج، واحد لكل عميل. صاحبه يعدّله أو يسحبه، والفريق يشيله بسبب، والتقييم اللي اتشال بيمنع تقييم جديد من نفس العميل (Q10). الملخص (count/sum) بيتحدث بـ upsert ذرّي. صور المتجر: Logo و Cover و Gallery، والـ 360 بعلم المتجر وبيختفي (من غير ما يتمسح) لو العلم اتقفل. مفيش viewer.

## 5) Commerce
- السلة: سلة منتجات فعلية واحدة لكل عميل، فيها منتجات من أكتر من متجر، وكل سطر بيحفظ السعر اللي العميل شافه.
- الـ Checkout (Idempotency-Key): لو سعر أو توفر اتغير، الطلب بيترفض والسلة بتتحدث بالأسعار الجديدة. غير كده: طلب لكل متجر (Q5)، وخصم المخزون (Q2)، وتفضية السلة، ورابط `wa.me` بالأرقام.
- الحالات: Requested → Contacted → Paid → Shipped → Delivered. ينفع تتخطى خطوة لقدام، والإلغاء قبل Shipped بسبب وبيرجّع المخزون. الطلبات اللي فضلت Requested أكتر من 48 ساعة بتتلغي تلقائي (Q9).
- العملة: الدفع بعملة المتجر، والتقدير بعملة العميل للعرض بس. ولو مزود الأسعار واقع، مفيش تقدير والشراء بيكمل عادي.

## 6) EF
`MapMoney` / `MapApproval` (complex properties)، والنصوص `jsonb` (نفس الـ convention الموجود)، والـ sequences: `stores.store_number_seq` و `commerce.order_number_seq`. كل موديول ليه `AddXModule(configuration)`. لسه متربطوش بالـ host ومفيش migrations.

## الباقي
- Controllers و Endpoints، وتسجيل الموديولات في الـ host.
- الـ migrations: بعد ما `feature/initial-migrations` يتدمج.
- مزود أسعار الصرف، ومخزن الإعدادات (S2)، والـ outbox.
