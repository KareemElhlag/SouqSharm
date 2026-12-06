<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: Bookables (الأنشطة والكورسات والخدمات)

المرجع الكامل: `SouqSharm-BackEnd/SouqSharm/docs/plans/activities-courses-services.md` (اتوافق عليه: "يلا نفذ كله بالترتيب" + اختيارات AskUserQuestion).

## Goal and scope
موديول جديد `Bookables` يخلّي المتجر اللي عنده الـ capability ينشر نشاط أو كورس أو خدمة، والفريق يراجعه ويوافق عليه، والعميل يتصفح ويبعت طلب حجز يروح WhatsApp للفريق، ويقيّم. التنفيذ بالترتيب: Capabilities، ثم SharedKernel، ثم Domain و Details، ثم Application، ثم Infrastructure، ثم Api، ثم الحجز، ثم التقييم.

## Non-goals
الـ migrations (مؤجلة لحد الـ initial migrations على develop)، والدفع، وحجز الأماكن (الطاقة بتتراجع يدوي)، والخصومات، والجلسات والحضور في الكورسات، وفلترة الأنشطة بالتاريخ، والبحث بالمسافة.

## Domain and invariants
- `Bookable` (Kind = Activity / Course / Service): المحتوى المترجم، والفئة، والسعر بعملة المتجر (> 0)، و PriceUnit، والمدة، و DeliveryMode، والمكان، والصور (20 بالكتير)، و Details مكتوبة لكل نوع ومعاها رقم النسخة، والموافقة، والأرشفة، و SearchText، و NextStartOn للكورسات بس.
- أي تعديل يشوفه العميل بيرجّع العرض Pending. المؤرشف مينفعش يتعدل، ولما يرجع من الأرشيف بيبقى Pending. الموافقة لازم تكون بكل اللغات، ومينفعش تشيل الوصف أو أي ميزة.
- الـ Details: نسخة 1 لكل نوع، والتحقق في الدومين (الأعداد والأوقات والأيام واللغات والـ options)، والسعر جوه الـ options بنفس العملة.
- `BookableCategory`: شجرة ليها Kind، وفيها مستوى واحد للأب، ولما تتقفل مبتاخدش عروض جديدة.
- `BookingRequest`: الحالات Requested ثم Contacted ثم Confirmed ثم Completed، و Cancelled بسبب قبل Completed، والحالات لقدام بس، والانتهاء بعد 48 ساعة لو فضل Requested. السعر بيتنسخ وقت الطلب، والرقم `BK-…`.
- اختبارات الدومين بتثبت كل قاعدة من دول.

## Contracts
- التاجر (`account:merchant`): POST/GET `api/merchant/{kind}`، و GET/PUT `api/merchant/{kind}/{id}`، و PUT `…/{id}/details`، و POST/DELETE `…/{id}/media`، و POST `…/{id}/archive` و `/unarchive`، و GET `api/merchant/bookings` و `api/merchant/bookings/{id}`.
- الفريق (`catalog.manage`): GET `api/admin/bookables/pending?kind`، و GET `api/admin/bookables/{id}`، و POST `…/{id}/approve` و `…/{id}/reject`، و `api/admin/bookable-categories` (GET/POST/PUT).
- الفريق (`orders.manage`): GET `api/admin/bookings`، و GET `api/admin/bookings/{id}`، و POST `api/admin/bookings/{id}/status`.
- العام: GET `api/{kind}`، و `api/{kind}/{id}`، و `api/{kind}/categories`.
- العميل (`account:individual` + `account:verified`): POST `api/bookings` (Idempotency-Key)، و GET `api/bookings`، و `api/bookings/{id}`، و POST `api/bookings/{id}/cancel`.
- Contracts جديدة: `IBookableDirectory` (للتقييم). و Stores.Contracts فيها `PublishCapabilities` و `StoreInfo.CanPublish` و `IStoreSellingIndex.ListStoresThatCannotPublishAsync`. و Reviews فيها `ReviewTarget.Bookable` ومسارات `api/{kind}/{id}/reviews`.

## Persistence and migration
schema `bookables`، وفيه:
- جدول `bookables`: أعمدة للفلترة، و jsonb للمحتوى والصور والـ details، و indexes على (kind, approval_state, is_archived) و (store_id, kind) و category_id و price_amount.
- جدول `bookable_categories`.
- جدول `booking_requests`.
- sequence لرقم الحجز.

مفيش migration في الطلب ده (قرار Karim: مؤجلة لحد الـ initial migrations على develop). الـ Build بيثبت الـ model.

## Security and isolation
- المتجر بييجي من حساب التاجر بس، وعرض أو حجز بتاع متجر تاني بيرجّع 404.
- الإنشاء محتاج `CanPublish(capability)` بتاعة النوع.
- العام بيشوف بس المعتمد وغير المؤرشف، ولازم المتجر يكون Active وعنده الـ capability (الاستبعاد جوه الـ query).
- الحجز محتاج حساب متأكد، والعميل بيشوف حجوزاته بس.
- النصوص محدودة الطول وبتتفحص بـ TextRules. الـ jsonb صارم: أي حقل مش معروف بيترفض.
- الصور بتاخد claim بـ purpose `bookable-media`، ورفعها تحت rate limit `uploads`.

## Errors and messages
- كتالوج جديد `Bookables.errors.json` بالبادئة `BKB` (en/ar/ru)، فيه مجموعات: Bookable، و Details، و Category، و Booking، و Capability، و Store.
- مفتاح جديد في Reviews للـ target لو احتاجنا.
- اختبار التطابق بين الكتالوج والكود.

## Test plan
- `tests/SouqSharm.Bookables.UnitTests`: الدومين (المحتوى والموافقة والأرشفة والصور)، والـ Details (حالة صح وحالات رفض لكل نوع، وقراءة ملفات JSON ثابتة)، والـ use cases بـ fakes (عزل التاجر، والـ capability، والطابور، والموافقة بالـ version، والكتالوج العام، والحجز بالـ idempotency والحالات والانتهاء).
- Stores: الـ capability الجديدة و `CanPublish`.
- Reviews: الـ target الجديد.
- الاختبارات المعمارية: قواعد الاعتماد، وكل action ليه صلاحية.
- اختبارات HTTP المتكاملة مؤجلة مع الـ migration.

## Time and dependencies
كل الوقت من `IClock`، وده يشمل الإنشاء والموافقة والحجز والانتهاء. `BookingExpiryJob` بيشتغل كل 15 دقيقة. الإشعارات بتتبعت عن طريق Outbox. مفيش خدمة خارجية، ورابط WhatsApp بيتبني محلي.

## Documentation plan
- `SouqSharm-BackEnd/SouqSharm/docs/build/20-bookables.md` (جديد)
- `SouqSharm-BackEnd/SouqSharm/docs/build/19-system-overview.md` (تحديث)
- `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md` (سطر جديد)
- `SouqSharm-BackEnd/SouqSharm/docs/plans/activities-courses-services.md` (الحالة)

## Rollout and rollback
- إعدادات `Bookables:WhatsAppNumber` و `Bookables:RequestedExpiryHours` (الافتراضي 48).
- الموديول بيتسجل بـ `AddModule<BookablesModule>()`. للرجوع نشيل السطر ده.
- الجداول مش هتتعمل غير مع الـ migration، فمفيش endpoint هيشتغل على قاعدة بيانات قبل كده.
