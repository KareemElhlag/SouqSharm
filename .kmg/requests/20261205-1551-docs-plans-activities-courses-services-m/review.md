<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Review: Bookables (الأنشطة والكورسات والخدمات)

## Plan conformance
ماشي على الخطة (`docs/plans/activities-courses-services.md`) خطوة بخطوة، وكل حاجة جاية بالترتيب ده:
1. Capabilities: `Courses = 64`، والـ mirror في Contracts (`PublishCapabilities`)، و `StoreInfo.Capabilities` و `CanPublish`، و `ListStoresThatCannotPublishAsync`.
2. SharedKernel: `Translations`، والمنتج بقى يستخدمه من غير ما سلوكه يتغير.
3. موديول `Bookables` كامل: Domain، و Details v1، و Application، و Infrastructure، و Api.
4. الحجز.
5. التقييم: `ReviewTarget.Bookable`.

**التغييرات عن الخطة:**
- `meetingPoint` في details النشاط بقى فيه العنوان بس، والإحداثيات بقت أعمدة على العنصر عشان ما تتكررش.
- الـ jsonb المخزن فيه `"kind"`، عشان الصف يتقري لوحده.
- `NextStartOn` اتغير لـ `LastIntakeOn`، عشان القيمة ما تقدمش مع الوقت.
- الـ migration اتأجلت، وده قرار كريم.

## Architecture and layering
- الـ Domain بيعتمد على SharedKernel بس.
- الـ Application بيتعامل مع Identity و Stores و SharedServices عن طريق Contracts بس.
- Reviews بيستخدم `Bookables.Contracts` بس.
- قواعد Dependency جديدة اتضافت للمشاريع الخمسة، ومعاها `RowVersionTests` و `ControllerSecurityTests`.
- الـ Controllers بتترجم HTTP لأوامر بس.
- اتعاد استخدام: `Approval`، و `MapApproval`/`MapMoney`، و `MediaItem` + `IStoredObjects` (purpose جديد `bookable-media`)، و `DbSequence`، و `ModuleDbContext`، والـ Outbox (`INotificationService`).
- `DetailsJson` اتقسم ملفين عشان قاعدة الحجم.

## Correctness and invariants
الاختبارات اللي بتثبت كل قاعدة:
- **الأنواع ووحدات السعر وطرق التقديم:** `EachKind_HasItsPriceUnitsAndDeliveryModes`
- **الرجوع لـ Pending:** `AnyChangeTheCustomerSees_GoesBackToPending`، و `SameValuesAgain_DoNotResubmit`
- **الموافقة بكل اللغات (المحتوى والتفاصيل):** `Approve_NeedsEveryLanguage_InContentAndDetails`
- **الفريق ما يغيّرش غير النصوص:** `Approve_CannotChangeAnythingButTexts`
- **الـ version:** `TeamApproval_IsGuardedByTheVersion_AndTakesTranslatedDetails`
- **الـ jsonb صارم وبنسخة:** golden files، و `InvalidService_NamesTheField`، و `InvalidActivity_NamesTheField`، و `MissingVersion_MeansTheCurrentOne_AndAFutureVersionIsRefused`
- **الحجز:** الـ idempotency (`SameKeyAgain_ReturnsTheSameRequest`)، والجدول والعدد، والـ intake، وأيام الخدمة وساعاتها والـ lead time والـ options، والحالات لقدام بس، والإلغاء بسبب، والانتهاء بعد 48 ساعة.

## Security and isolation
- **التاجر:**
  - المتجر بييجي من الـ JWT.
  - عنصر متجر تاني أو نوع تاني بيرجع 404 (`AnotherStoresItem_OrAnotherKind_IsNotFound`).
  - الإنشاء محتاج capability النوع، والمتجر يكون Active.
  - الحجوزات قراءة بس.
- **العميل:**
  - الحجز عليه `Individual` و `Verified`.
  - حجوزاته بس، وغيرها بيرجع 404.
  - بيلغي قبل Confirmed بس.
- **الفريق:** `catalog.manage` للعناصر والفئات، و `orders.manage` للحجوزات.
- **العام:** بيشوف العناصر المعتمدة من متجر Active عنده الـ capability، والاستبعاد جوه الـ query.
- **المدخلات:**
  - النصوص بتتفحص بـ `TextRules`.
  - الـ JSON بيرفض أي حقل مش معروف.
  - لغات نصوص التفاصيل لازم تكون من لغات المنصة.
  - الملاحظات 1000 حرف بالكتير.
  - الـ Idempotency-Key طوله 100 بالكتير.

## Contracts and errors
- كتالوج `Bookables.errors.json` جديد فيه 42 مفتاح بالإنجليزي والعربي والروسي، ومطابق للكود (`ErrorCatalog_MatchesTheCodes`).
- قوالب إشعارات جديدة: `BKB.Booking.Requested` و `BKB.Booking.StatusChanged`.
- `StoreInfo` زاد عليه باراميتر اختياري في الآخر، فالمستدعين القدام ما اتأثروش.
- `IStoreSellingIndex` زاد عليه method جديدة، والـ fakes اتحدثت.
- `ReviewTarget.Bookable = 3`.

## Time, performance and reliability
- الوقت كله من `IClock`.
- `BookingExpiryJob` بيشتغل كل 15 دقيقة على دفعات 100.
- القوايم بصفحات.
- الكتالوج query واحد، والصور بروابط موقعة في مرة واحدة.
- الـ details بتتقارن بالـ JSON بتاعها (`ValueComparer`).
- الإشعار بيتبعت بعد الحفظ. لو فشل، الحجز ما بيقعش، والإشعار ما بيتبعتش.

## Tests
- Visual Studio (2026-12-06): Rebuild 55/55. Run All: 763 نجحوا، 0 فشلوا، 118 Skipped.
- الجديد:
  - `Bookables.UnitTests`: 57 اختبار.
  - `StoreCapabilitiesContractTests`: 2.
  - `TranslationsTests`: 3.
  - اختبار Reviews للعناصر.
- مش متختبر:
  - الـ persistence، والـ queries الحقيقية، والـ HTTP. ده مستني الـ migration.
  - الـ ExpiryJob نفسه. الـ handler بتاعه متختبر.

## Findings and decisions
- **decision:** التاريخ والـ "النهارده" في الحجز بـ UTC في v1. مصر UTC+2، فأول ساعتين في اليوم ممكن يبانوا تاريخ امبارح. المتبقي: إعداد timezone للمنصة.
- **decision:** إشعار الحجز best-effort. الفريق بيتابع على WhatsApp في كل الأحوال.
- **gap:** اسم option الـ `pickup` في النشاط ثابت بالإنجليزي ("Pickup"). مقبول في v1، والعرض في الواجهة بيترجمه من الكود.
- **gap:** حجزين بنفس المفتاح في نفس اللحظة: التاني بياخد 409 عام من الـ unique index، مش رسالة مخصصة.
- **gap:** المسارات الثابتة اللي تحت `api/{kind}` (زي `api/courses/categories`) مش متضاربة مع `{id:guid}`. اتراجعت بالـ route constraints.
- مفيش defects مفتوحة.
