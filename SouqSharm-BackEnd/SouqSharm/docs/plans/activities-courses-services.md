# خطة: الأنشطة والكورسات والخدمات

> خطة بس: مفيش كود ولا migrations ولا اختبارات. الفرع `feature/plan-activities` طالع من `develop` (`1ab06b0`)، بعد ما فروع السوق و `docker-dev-env` اتدمجوا.
> أي حاجة مش متفق عليها مكتوبة تحت **محتاج قرار** في آخر الملف، ومعاها اختياري.
>
> **الحالة (2026-12-06):** اتنفذت الخطوات من 1 لـ 9 و 11 على `feature/bookables` (`docs/build/20-bookables.md`). الخطوة 10 (الـ migration) مؤجلة. التغييرات عن الخطة: إحداثيات نقطة التجمع بقت أعمدة على العنصر، و `NextStartOn` اتغير لـ `LastIntakeOn`، والـ jsonb المخزن فيه `kind`.

## 1) اللي موجود

### نعيد استخدامه زي ما هو
| الموجود | فين | هنستخدمه في إيه |
|---|---|---|
| `StoreCapabilities` (`Services = 2`، `Activities = 4` موجودين فعلاً) و `Allows()` و `IsValid()` | Stores.Domain | الفلاج لكل نوع. ناقص `Courses` بس (شوف 3) |
| defaults لكل فئة متجر (`StoreCategory.DefaultCapabilities`) والفريق بيعدّلها (`PUT api/admin/store-categories/{id}`، `PUT api/admin/stores/{id}/capabilities`) | Stores | من غير تغيير |
| `Store.CanPublish(required)` | Stores.Domain | عام فعلاً لأي capability |
| `Approval` / `ApprovalState` / `ApprovalErrors` + `MapApproval` | SharedKernel | موافقة كل عرض، بنفس القواعد بتاعة المنتج |
| `LocalizedText` (jsonb) و `LanguageCode` و `ISupportedLanguages` (`Platform:Languages`) | SharedKernel | الاسم والوصف والنصوص المترجمة، وكلهم مطلوبين وقت الموافقة |
| `Money` و `Currency` و `MapMoney` | SharedKernel | السعر بعملة المتجر |
| `MediaItem` + `IStoredObjects` (claim و release وروابط موقّعة) + `api/files` | SharedKernel + Storage | الصور. محتاجين purpose جديد `bookable-media` |
| `IClock` و Result و كتالوجات الأخطاء و `PagedList` و `ModuleDbContext` و xmin | SharedKernel | زي كل موديول |
| `[Audited]` + `AuditTrailInterceptor` | SharedKernel.Infrastructure | تتبع تعديلات العرض والحجز |
| Outbox + `INotificationService` | NotificationCenter | إشعار للتاجر والفريق عند طلب حجز أو تغيير حالته |
| شكل طابور المراجعة (`ListPending…` الأقدم الأول) و `ExpectedVersion` في الموافقة (409 لو العرض اتغير) | Listings/Stores | نفس الشكل، بس query جديد |
| Reviews: تقييم 1–5 + تعليق، والملخص الذرّي | Reviews | محتاجين target جديد (شوف 7) |
| `IStoreSellingIndex` (الاستبعاد جوه الـ query) | Stores.Contracts | محتاجين نعمّمه لأي capability |
| رابط WhatsApp و Idempotency-Key ورقم من sequence | Commerce | نفس الفكرة للحجز، بس كـ كود جديد (شوف 6) |

### مرتبط بالمنتجات ومينفعش
- المخزون: `StockMovement` و `UpdateStockCommand` و `IStockReservations`. مفيش مخزون هنا، والطاقة (السعة) حاجة مختلفة.
- الـ Variants (لون ومقاس) والباركود و SKU و Extras بشكلها الحالي (`ProductId`). الـ Extras ممكن نعمل منها فكرة "options" جوه الـ jsonb.
- السلة و `IListingCatalog.QuoteAsync` و `OrderRequest`، لإنهم مبنيين على سطور منتجات ومخزون.
- `ProductOffer` (الخصومات): مربوط بـ `ProductId`. الخصومات على العروض دي **مش في النسخة الأولى**.
- `ProductContent` و `ListingTexts`: موجودين في Listings، ومينفعش موديول تاني يعتمد عليهم (شوف محتاج قرار 2).
- `ReviewTarget` (Store و Product بس) و `IProductDirectory`.
- `StoreInfo.CanSellProducts`: خاص بالمنتجات. محتاجين `Capabilities` في `StoreInfo`.

## 2) القرار: موديول واحد ولا 3

| | 3 موديولات (Activities، Courses، Services) | موديول واحد `Bookables` فيه 3 أنواع |
|---|---|---|
| الإيجابيات | كل نوع يكبر لوحده، وعزل كامل، ومفيش `switch` على النوع | المشترك (حوالي 70%: المحتوى، والصور، والسعر، والموافقة، والطابور، والكتالوج، والحجز) يتكتب مرة واحدة، و schema واحد، وطابور مراجعة واحد، وكتالوج عام واحد، ومسار حجز واحد |
| السلبيات | تكرار نفس الكود 3 مرات (aggregate، repos، queries، controllers، حجز)، و 3 schemas و 3 طوابير و 3 كتالوجات، وأي إصلاح بيتعمل 3 مرات | النوع اللي هيكبر أكتر (الكورسات بجلساتها) ممكن يتقل على الموديول، وفيه `Kind` و `switch` في التحقق من الـ details |
| التكلفة لو غيّرنا رأينا | دمجهم بعدين صعب | فصل نوع بعدين سهل نسبياً، لإن كل نوع ليه details و validator لوحده |

**اختياري: موديول واحد `Bookables`** فيه `Kind = Activity | Course | Service`:
- aggregate واحد `Bookable`، والجزء الخاص بكل نوع `Details` مكتوب كـ value object لوحده (`ActivityDetails` و `CourseDetails` و `ServiceDetails`) وبيتحفظ jsonb.
- بياخد من SharedKernel بس، وبيكلم Stores و Identity و Storage عن طريق Contracts. Reviews و Commerce مش بيلمسوه.
- لو نوع كبر بعدين (مثلاً الكورسات بقى ليها جدول جلسات وحضور)، نطلّعه موديول لوحده.
- الاسم: `Bookables` (اتقرر). الاسم القديم `Offerings` كان بيتلخبط مع "Offers" بتاعة خصومات المنتجات.

## 3) الفلاج (Capabilities)
- نضيف `Courses = 64` على `StoreCapabilities`، ونحدّث `All`. `Services` و `Activities` موجودين.
- defaults مقترحة للفئات (والفريق يعدّلها من الـ endpoints الموجودة):

| فئة المتجر (مثال) | Products | Activities | Courses | Services |
|---|---|---|---|---|
| مطاعم | ✅ | | | |
| غوص ورحلات بحرية | | ✅ | ✅ | |
| مراكز تدريب ولغات | | | ✅ | |
| صالونات وسبا | ✅ | | | ✅ |
| صيانة وخدمات منازل | | | | ✅ |

- `CanPublish(StoreCapabilities.Activities)` (وكده للباقي) شغال من غير تعديل، لإنه عام. اللي هيتعدّل:
  - `StoreInfo` يزيد عليه `Capabilities` (int) و `CanPublish(capability)`، ونسيب `CanSellProducts` عشان التوافق.
  - `IStoreSellingIndex` يبقى `ListStoresThatCannotPublishAsync(capability)`، ونسيب الدالة القديمة wrapper للمنتجات.
- لو الفريق شال capability من متجر، عروض النوع ده بتختفي من العام (الاستبعاد جوه الـ query)، ومش بتتمسح. ودي نفس قاعدة المنتجات.

## 4) شكل البيانات

### الـ aggregate `Bookable` (الحقول المشتركة)
| الحقل | التخزين | ليه |
|---|---|---|
| `Id`، `StoreId`، `Kind` | أعمدة | فلترة وعزل التاجر |
| `CategoryId` | عمود → `bookable_categories` (شجرة لكل Kind) | فلترة بالفئة وفروعها |
| `Content` (الاسم، والوصف، والـ highlights، كلهم `LocalizedText`) + `SourceLanguage` | jsonb (نفس converter الترجمة) | ترجمة. البحث بيبقى من `SearchText` |
| `SearchText` | عمود text + index (`pg_trgm` بعدين) | البحث بكل اللغات |
| `Price` (amount + currency) + `PriceUnit` (`PerPerson` / `PerGroup` / `PerHour` / `PerCourse` / `Fixed`) | أعمدة | فلترة وترتيب بالسعر |
| `DurationMinutes` | عمود (nullable) | فلترة بالمدة |
| `DeliveryMode` (`OnSite` / `Online` / `AtCustomer`) | عمود | فلترة (كورس أونلاين، خدمة في البيت) |
| `Location` (lat، lng، area code) | أعمدة (nullable) | فلترة بالمنطقة، وبعدين بالمسافة |
| `Media` | jsonb (قايمة `MediaItem`) | زي المنتج |
| `Approval` | complex (MapApproval) | الموافقة |
| `IsArchived`، `CreatedAtUtc`، `Version` (xmin) | أعمدة | |
| `Details` + `DetailsVersion` | jsonb + عمود int | الحقول الخاصة بكل نوع |

**Indexes:**
- `(kind, approval_state, is_archived)`، و `(store_id, kind)`، و `(category_id)`، و `(price_amount)`، و `(search_text)`.
- GIN بـ `jsonb_path_ops` على `details`، بس لو حصل فعلاً فلتر بـ `@>` على قيمة جوه الـ details (مثلاً `level` و `language` في الكورسات). مش من الأول. القاعدة: أي حقل بيتفلتر بيه كتير يتنقل عمود.

### Activity (نشاط: غوص، سفاري، رحلة بحرية)
```json
{
  "v": 1,
  "meetingPoint": { "lat": 27.9158, "lng": 34.3299, "address": { "ar": "خليج نعمة، المرسى 3", "en": "Naama Bay, Marina 3" } },
  "schedule": { "type": "weekly", "days": ["sat", "mon", "wed"], "startTimes": ["09:00", "14:00"] },
  "capacity": { "minPeople": 2, "maxPeople": 12 },
  "minAge": 10,
  "difficulty": "easy",
  "guideLanguages": ["ar", "en", "ru"],
  "includes": [ { "ar": "معدات الغطس", "en": "Snorkeling gear" } ],
  "excludes": [ { "ar": "الصور", "en": "Photos" } ],
  "requirements": [ { "ar": "إجادة السباحة", "en": "Able to swim" } ],
  "pickup": { "available": true, "priceAmount": 100 }
}
```
الأعمدة: `DurationMinutes` (240)، و `DeliveryMode = OnSite`، و `Location` من نقطة التجمع.

### Course (كورس: غوص PADI، لغة، تدريب)
```json
{
  "v": 1,
  "level": "beginner",
  "language": "en",
  "certificate": { "issued": true, "issuer": "PADI" },
  "sessions": { "count": 8, "minutesEach": 90 },
  "intakes": [ { "startsOn": "2027-01-10", "seats": 15 }, { "startsOn": "2027-02-07", "seats": 15 } ],
  "syllabus": [ { "title": { "ar": "أساسيات الأمان", "en": "Safety basics" }, "minutes": 90 } ],
  "prerequisites": [ { "ar": "سن 12 سنة فأكبر", "en": "Age 12+" } ],
  "instructor": { "name": "Ahmed Samir", "bio": { "en": "Instructor since 2015" } }
}
```
الأعمدة: `DeliveryMode` (`OnSite` أو `Online`)، و `PriceUnit = PerCourse`، و `DurationMinutes` (إجمالي الجلسات). أقرب `startsOn` ممكن نحطه عمود `NextStartOn` لو هنفلتر بالتاريخ (محتاج قرار 5).

### Service (خدمة: سباكة، تنظيف، مساج، تصليح)
```json
{
  "v": 1,
  "serviceArea": { "areas": ["sharm-naama", "sharm-hadaba"], "radiusKm": 15 },
  "availability": { "days": ["sat", "sun", "mon", "tue", "wed", "thu"], "from": "10:00", "to": "22:00" },
  "leadTimeHours": 24,
  "options": [
    { "code": "deep", "name": { "ar": "تنظيف عميق", "en": "Deep clean" }, "priceAmount": 250 },
    { "code": "windows", "name": { "ar": "زجاج", "en": "Windows" }, "priceAmount": 80 }
  ],
  "includes": [ { "ar": "المواد", "en": "Supplies" } ]
}
```
الأعمدة: `DeliveryMode = AtCustomer` أو `OnSite`، و `PriceUnit = PerHour` أو `Fixed`. أسعار الـ options جوه الـ details بنفس عملة المتجر.

## 5) الـ jsonb: التحقق والتغيير
- **في الكود:** لكل نوع record مكتوب بأنواعه (`ActivityDetailsV1`)، و factory في الدومين بيرجّع `Result` بمفاتيح `BKB.Details.*`. أمثلة: العدد من 1 لـ 100، والأوقات `HH:mm`، والأيام من قايمة معروفة، واللغات من `ISupportedLanguages`، والنصوص `LocalizedText` فيها لغة المصدر وتتكمّل وقت الموافقة زي المنتج.
- **القراءة والكتابة:** `System.Text.Json` بـ options صارمة (camelCase، والحقول المجهولة مرفوضة وقت الكتابة، و required members). `v` جوه الـ JSON، ونفس الرقم في عمود `details_version` عشان نعدّ النسخ القديمة بـ query.
- **لما الشكل يتغير:**
  1. **تغيير بيتوافق** (حقل اختياري جديد): من غير ما نزوّد `v`، والقراءة بتدّي قيمة افتراضية.
  2. **تغيير بيكسر**: `V2` جديد + upcaster في الكود (`V1 → V2`) بيشتغل وقت القراءة، فالصفوف القديمة بتشتغل على طول. الكتابة دايماً بآخر نسخة.
  3. **تنظيف**: EF migration فيها SQL بيحدّث الـ jsonb (`jsonb_set` أو `jsonb_build_object`) ويزوّد `details_version`، على دفعات لو الجدول كبير. بعدها نشيل الـ upcaster القديم.
- **اختبارات:** ملف JSON ثابت (golden) لكل نسخة ولكل نوع: بيتقري ويتحول لآخر نسخة، وبعدين بيتكتب. واختبارات رفض لكل قاعدة.

## 6) الحجز
مفيش مخزون ولا سلة. المقترح:
- العميل يبعت **طلب حجز** (`BookingRequest`): العرض، والتاريخ والوقت أو الـ intake، وعدد الأشخاص، والـ options، والملاحظات، و `Idempotency-Key`.
- السعر بيتنسخ وقت الطلب.
- الحالات: `Requested → Contacted → Confirmed → Completed`، و `Cancelled` بسبب قبل `Completed`. الطلبات اللي فضلت Requested بتنتهي بعد مدة.
- الرد فيه رابط WhatsApp للفريق، زي الـ Checkout بالظبط، ورقم `BK-…`.
- إشعار للتاجر والفريق عن طريق الـ Outbox.
- مفيش حجز للطاقة في النسخة الأولى. الفريق بيتأكد على WhatsApp.

الحجز بالشكل ده **محتاج قرار 3**.

## 7) الـ Endpoints المتوقعة (أسماء بس)
بمسار لكل نوع: `{kind}` = `activities` أو `courses` أو `services`، والكود واحد جوه الموديول.

**التاجر** (`account:merchant`، والـ capability مطلوبة للإنشاء):
- `POST /api/merchant/{kind}`، و `GET /api/merchant/{kind}`، و `GET` / `PUT /api/merchant/{kind}/{id}`.
- `PUT /api/merchant/{kind}/{id}/details`.
- `POST` / `DELETE /api/merchant/{kind}/{id}/media`.
- `POST /api/merchant/{kind}/{id}/archive` و `/unarchive`.
- `GET /api/merchant/bookings`، و `GET /api/merchant/bookings/{id}` (قراءة).

**الفريق:**
- `GET /api/admin/bookables/pending?kind`، و `GET /api/admin/bookables/{id}`، و `POST …/{id}/approve` و `POST …/{id}/reject` (`catalog.manage`).
- `GET` / `POST` / `PUT /api/admin/bookable-categories?kind` (`catalog.manage`).
- `GET /api/admin/bookings`، و `GET /api/admin/bookings/{id}`، و `POST /api/admin/bookings/{id}/status` (`orders.manage`).

**العام:**
- `GET /api/{kind}` (فئة، ومتجر، وبحث، وسعر، ومدة، و mode، ومنطقة، وترتيب)، و `GET /api/{kind}/{id}`، و `GET /api/{kind}/categories`.
- التقييمات: `GET /api/{kind}/{id}/reviews`، و `PUT` / `DELETE …/reviews/mine`.

**العميل:**
- `POST /api/bookings` (`Idempotency-Key`، وحساب متأكد)، و `GET /api/bookings`، و `GET /api/bookings/{id}`، و `POST /api/bookings/{id}/cancel`.

## 8) ترتيب التنفيذ
كل خطوة بتتبني وتتختبر لوحدها، وكل خطوة commit لوحده.

1. **Capabilities:** `Courses = 64`، و `StoreInfo.Capabilities` / `CanPublish(cap)`، وتعميم `IStoreSellingIndex`، و defaults الفئات. ← unit tests.
2. **SharedKernel:** لو اتفقنا (محتاج قرار 2)، ننقل نمط "المحتوى المترجم + الموافقة بالترجمات" لـ SharedKernel عشان المنتج والعرض يستخدموه. ← اختبارات المنتج الحالية لازم تعدّي زي ما هي.
3. **Bookables.Domain:** `Bookable` (المحتوى، والسعر، و PriceUnit، و DeliveryMode، والصور، والموافقة، والأرشفة، و SearchText)، والكتالوج `Bookables.errors.json`. ← unit tests.
4. **الـ Details:** `ActivityDetailsV1` و `CourseDetailsV1` و `ServiceDetailsV1` + validators + serializer + golden JSON tests.
5. **Bookables.Application:** use cases التاجر (إنشاء، وتعديل، وصور مع claim و release، وأرشفة) والفريق (طابور، وموافقة بالـ version، ورفض)، والفئات. ← unit tests بـ fakes.
6. **Bookables.Infrastructure:** schema `bookables` و mapping (أعمدة + jsonb + indexes) و queries الكتالوج مع الاستبعاد. ← Build. الـ persistence tests بعد الـ migration.
7. **Bookables.Api:** controllers التاجر والفريق والعام، والتسجيل في الـ host، والاختبارات المعمارية.
8. **الحجز** (بعد قرار 3): `BookingRequest` والحالات والانتهاء والـ WhatsApp والـ Outbox، والـ endpoints.
9. **Reviews:** target جديد `Bookable` + `IBookableDirectory` (Contracts).
10. **Migration** على `develop` للـ schema الجديد، وبعدها اختبارات HTTP المتكاملة على Docker.
11. **التوثيق:** doc تصميم + build-log + تحديث `19-system-overview.md`.

## محتاج قرار
> **اتقرر (2026-12-05):** كل البنود دي اتوافق عليها باختياري، والاسم `Bookables`، والـ migration (خطوة 10) مؤجلة لحد ما الـ initial migrations تتعمل على `develop`.

| # | السؤال | اختياري |
|---|---|---|
| 1 | اسم الموديول | **اتقرر: `Bookables`**، لإنه أنسب للأنواع التلاتة، و`Experiences` مش ماشية مع الخدمات |
| 2 | ننقل "المحتوى المترجم + الموافقة بالترجمات" (`ProductContent` / `ListingTexts`) لـ SharedKernel، ولا نكرره في الموديول الجديد؟ | ننقل جزء عام (`TranslatableContent` + helper للترجمات) لـ SharedKernel، والمنتج يستخدمه من غير تغيير سلوك |
| 3 | الحجز: طلب → WhatsApp الفريق زي الـ Checkout؟ ومين يغيّر الحالة: الفريق بس ولا التاجر كمان؟ وانتهاء Requested بعد كام ساعة؟ | طلب → WhatsApp، والفريق بس (`orders.manage`)، والتاجر قراءة، والانتهاء بعد 48 ساعة |
| 4 | الطاقة (عدد الأماكن): نحجز أماكن وقت الطلب، ولا الفريق يتأكد يدوي؟ | يدوي في النسخة الأولى، و `capacity` جوه الـ details للعرض بس |
| 5 | الفلترة بالتاريخ (الكورسات اللي بتبدأ بعد تاريخ معين، والأنشطة المتاحة يوم معين) | `NextStartOn` عمود للكورسات بس. الأنشطة من غير فلترة تاريخ في النسخة الأولى |
| 6 | الخصومات على الأنشطة والكورسات والخدمات | مش في النسخة الأولى |
| 7 | المسارات: لكل نوع (`/api/activities`) ولا مسار موحد (`/api/bookables?kind=`) | لكل نوع، أوضح للفرونت. والكود واحد |
| 8 | فئات العروض: شجرة لوحدها لكل نوع ولا نستخدم فئات المنتجات | شجرة جديدة `bookable_categories` فيها `Kind` |
| 9 | التقييم: لأي عميل ولا لاحق حجز Completed بس | لأي عميل زي المنتجات دلوقتي، ونربطه بالحجز بعدين |
| 10 | حجز من غير حساب متأكد | لأ، نفس قاعدة الـ Checkout |
