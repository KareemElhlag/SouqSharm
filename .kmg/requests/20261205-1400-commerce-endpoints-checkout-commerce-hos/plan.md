<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: Commerce endpoints

## Goal and scope
فتح الـ use cases الموجودة في Commerce كـ HTTP endpoints للعميل (السلة، والـ Checkout، وطلباتي)، والتاجر (طلبات متجري قراءة بس)، والفريق (كل الطلبات وتغيير الحالة)، وتسجيل Commerce في الـ host بإعداداته (رقم الـ WhatsApp والقوالب والانتهاء).

## Non-goals
الدفع الإلكتروني، وتقدير العملة (مقفول)، وأي تغيير في قواعد الطلب، والـ migrations.

## Domain and invariants
مفيش تغيير في الدومين: السلة واحدة لكل عميل، والسعر اللي العميل شافه بيتحفظ، والـ Checkout بـ Idempotency-Key (نفس المفتاح بيرجع نفس الطلبات)، وطلب لكل متجر، والحالات لقدام بس، والإلغاء قبل Shipped بسبب ومعاه رجوع المخزون. الاختبارات الموجودة في `tests/SouqSharm.Commerce.UnitTests` بتثبت ده.

## Contracts
- العميل (`account:individual`): GET `api/cart`، و POST `api/cart/lines`، و PUT/DELETE `api/cart/lines/{lineId}`، و POST `api/checkout` (هيدر `Idempotency-Key`، و body اختياري `{ lineIds }`، ومحتاج كمان `account:verified` لإن فيه فلوس)، و GET `api/orders`، و GET `api/orders/{id}`.
- التاجر (`account:merchant`، قراءة بس): GET `api/merchant/orders?status`، و GET `api/merchant/orders/{id}`.
- الفريق (`orders.manage`): GET `api/admin/order-requests?status&storeId&number&from&to`، و GET `api/admin/order-requests/{id}`، و POST `api/admin/order-requests/{id}/status` `{ status, note }`.
- الردود: الـ records الموجودة (`CartView`، `CheckoutResponse`، `OrderDetails`، `OrderListItem`)، والأخطاء بالشكل الموحد.

## Persistence and migration
مفيش تغيير. الـ schema `commerce` موجود في الـ model، والـ migrations مع `feature/initial-migrations`.

## Security and isolation
العميل والتاجر من الـ JWT بس، وطلب حد تاني بيرجع 404 (موجود في الـ handlers). الـ Checkout محتاج حساب متأكد. كل `api/admin` عليه `orders.manage`. الـ Idempotency-Key طوله 100 بالكتير.

## Errors and messages
مفيش مفاتيح جديدة (`COM.*` الموجودة).

## Test plan
اختبارات معمارية: `Commerce.Api` في قواعد الـ Dependency، وكل action معلن صلاحيته، و `api/admin` عليه صلاحية. اختبار للـ controller: الـ Checkout بياخد المفتاح من الهيدر. اختبارات HTTP المتكاملة مؤجلة لحد الـ migrations.

## Time and dependencies
`IClock` في كل حاجة (موجود). `OrderExpiryJob` كل 15 دقيقة بيشتغل مع التسجيل.

## Documentation plan
`SouqSharm-BackEnd/SouqSharm/docs/build/18-marketplace-endpoints.md` (قسم Commerce)، و `SouqSharm-BackEnd/SouqSharm/docs/build/19-system-overview.md` (جديد: كل الموديولات والـ endpoints)، و `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md` (إعدادات Commerce)، و `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
إعدادات `Commerce:WhatsAppNumber` و `Commerce:MessageTemplates` و `Commerce:RequestedExpiryHours`. من غير رقم الـ WhatsApp الرابط بيطلع فاضي. الرجوع: نشيل سطر `AddModule<CommerceModule>`.
