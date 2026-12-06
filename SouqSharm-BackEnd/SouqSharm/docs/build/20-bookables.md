# 20 — Bookables: الأنشطة والكورسات والخدمات

> اتعمل 2026-12-06 على `feature/bookables`. الخطة: `docs/plans/activities-courses-services.md`.
> القرارات كلها اتاخدت باختيارات الخطة. الـ migration لسه ما اتعملتش، وهتتعمل مع الـ initial migrations على `develop`.

## الفكرة
موديول واحد `Bookables` بنوع (`Kind`): نشاط (`activities`)، أو كورس (`courses`)، أو خدمة (`services`).

الجزء المشترك بيتكتب مرة واحدة، وده بيشمل:
- المحتوى المترجم
- الفئة
- السعر بعملة المتجر
- وحدة السعر
- المدة
- طريقة التقديم
- المكان
- الصور
- الموافقة
- الأرشيف

الجزء اللي بيختلف من نوع للتاني اسمه `Details`. ده record مكتوب لكل نوع، وبيتحفظ jsonb ومعاه رقم نسخة.

## Capabilities
- `StoreCapabilities.Courses = 64` اتضافت. `Services = 2` و `Activities = 4` كانوا موجودين.
- `Stores.Contracts` فيها:
  - `PublishCapabilities`: نسخة مطابقة للـ flags، ومتأمنة باختبار.
  - `StoreInfo.Capabilities` و `CanPublish(capability)`: المتجر Active ومعاه الـ flag.
  - `IStoreSellingIndex.ListStoresThatCannotPublishAsync(capability)`.
- الـ defaults بتاعة كل فئة متجر بيظبطها الفريق من `PUT api/admin/store-categories/{id}`. أمثلة:
  - غوص: Activities + Courses
  - صيانة: Services

## القواعد حسب النوع
| النوع | وحدة السعر | طريقة التقديم | التفاصيل |
|---|---|---|---|
| Activity | PerPerson، PerGroup | OnSite | العنوان، والجدول (weekly/daily/on_request + المواعيد)، والعدد (من/لحد)، والسن، والصعوبة، ولغات المرشد، وإيه اللي متضمن وإيه اللي مش متضمن، والمتطلبات، والتوصيل من الفندق |
| Course | PerCourse، PerPerson | OnSite، Online | المستوى، ولغة الشرح، والشهادة، والجلسات، ومواعيد البداية (`intakes`)، والمنهج، والمتطلبات، والمدرب |
| Service | PerHour، Fixed | OnSite، AtCustomer | المناطق، وأيام وساعات العمل، والمهلة قبل الزيارة، والاختيارات بأسعارها، وإيه اللي متضمن |

أمثلة JSON كاملة موجودة في `tests/SouqSharm.Bookables.UnitTests/Golden/*.v1.json`، وهي العقد بتاع v1.

## الـ jsonb (`DetailsJson`)
- **صارم:**
  - أي حقل مش معروف بيترفض.
  - كل حقل بيتفحص، ولو فيه غلط الرد بيسمّي الحقل: `BKB.Details.FieldInvalid` مع `field` زي `capacity.maxPeople`.
- **لغات النصوص:** النصوص جوه التفاصيل `LocalizedText`، ولازم تكون بلغة المصدر ومن لغات المنصة. الفريق بيكمّل باقي اللغات وقت الموافقة.
- **الموافقة:** الفريق مسموح له يغيّر النصوص بس (`Shape`). أي تغيير تاني بيرجع `BKB.Details.Changed`.
- **النسخة:**
  - `"v"` جوه الـ JSON. لو مش موجود بيتحسب النسخة الحالية، ونسخة أكبر من الحالية بترجع `BKB.Details.VersionUnsupported`.
  - الصف المخزن فيه `"kind"` كمان.
  - العمود `details_version` بيعدّ الصفوف القديمة.
- **لما الشكل يتغير:**
  1. **إضافة اختيارية:** من غير ما نزوّد الـ `v`.
  2. **تغيير بيكسر:** `V2` + upcaster في `DetailsJson.Upcasters` (من 1 لـ 2) بيشتغل وقت القراءة.
  3. **تنظيف:** migration بـ `jsonb_set` بتعيد كتابة الصفوف، وبعدها نشيل الـ upcaster.
- **أعمدة للفلترة:**
  - `kind`، و `category_id`، و `price_amount`
  - `duration_minutes`، و `delivery_mode`، و `area_code`
  - `last_intake_on` للكورسات: آخر تاريخ بداية، عشان فلتر "يبدأ من" ما يقدمش مع الوقت.
  - مفيش GIN index لحد ما يظهر فلتر حقيقي جوه الـ details.

## الحجز (`BookingRequest`)
- **إنشاء الطلب:**
  - `POST api/bookings` بهيدر `Idempotency-Key`. لازم الحساب يكون عميل ومتأكد.
  - نفس المفتاح تاني بيرجّع نفس الطلب.
- **التحقق حسب النوع:**
  - **النشاط:** يوم من أيام الجدول، وميعاد من المواعيد، والعدد جوه الحدود.
  - **الكورس:** تاريخ من الـ intakes.
  - **الخدمة:** يوم وساعة جوه أوقات العمل، وبعد المهلة.
- **الـ options:** كودات اختيارات الخدمة، أو `pickup` للنشاط.
- **السعر والرد:**
  - السعر بيتنسخ، والإجمالي تقدير: للفرد أو للكورس × العدد، ولكل ساعة × الساعات، + الاختيارات.
  - الرد فيه رقم `BK-100001…` ورابط WhatsApp للفريق.
- **الحالات:**
  - `Requested → Contacted → Confirmed → Completed`، ولقدام بس.
  - `Cancelled` بسبب، قبل `Completed`.
  - العميل يقدر يلغي قبل `Confirmed` بس.
  - الفريق بس هو اللي يغيّر الحالة (`orders.manage`)، والتاجر بيقرا بس.
- **الانتهاء:** `BookingExpiryJob` كل 15 دقيقة بيلغي اللي فضل `Requested` أكتر من 48 ساعة.
- **التوقيت:**
  - التاريخ والساعة اللي العميل بيبعتهم محليين بتوقيت المنصة (`Platform:TimeZone`، الافتراضي `Africa/Cairo`).
  - "النهارده" والـ lead time بيتحسبوا بنفس التوقيت (`IPlatformTimeZone` في SharedKernel، والتوقيت الصيفي محسوب).
  - التخزين بيفضل UTC (`created_at_utc` وسجل الحالات)، و `date`/`time` في الطلب بيتسجلوا محليين زي ما العميل اختارهم.
- **الإشعارات:**
  - `BKB.Booking.Requested` للتاجر، و `BKB.Booking.StatusChanged` للعميل.
  - best-effort: لو الإشعار فشل، الحجز ما بيقعش.
- **الأماكن:** مفيش حجز للأماكن في v1، والفريق بيتأكد على WhatsApp.

## الـ Endpoints (28)
| Method | المسار | مين |
|---|---|---|
| POST · GET | `/api/merchant/{activities\|courses\|services}` | تاجر (الإنشاء محتاج الـ capability) |
| GET · PUT | `/api/merchant/{kind}/{id:guid}` | تاجر |
| PUT | `/api/merchant/{kind}/{id:guid}/details` | تاجر |
| POST · DELETE | `/api/merchant/{kind}/{id:guid}/media` | تاجر (رفع بـ purpose `bookable-media`) |
| POST | `/api/merchant/{kind}/{id:guid}/archive` · `/unarchive` | تاجر |
| GET | `/api/merchant/bookings` · `/{id:guid}` | تاجر (قراءة) |
| GET | `/api/admin/bookables/pending?kind=` · `/{id:guid}` | فريق: `catalog.manage` |
| POST | `/api/admin/bookables/{id:guid}/approve` · `/reject` | فريق: `catalog.manage` (بالـ version) |
| GET · POST · PUT | `/api/admin/bookable-categories` (`?kind=`) · `/{id:guid}` | فريق: `catalog.manage` |
| GET · POST | `/api/admin/bookings` · `/{id:guid}` · `/{id:guid}/status` | فريق: `orders.manage` |
| GET | `/api/{kind}` · `/{id:guid}` · `/categories` | عام |
| POST · GET | `/api/bookings` · `/{id:guid}` · `/{id:guid}/cancel` | عميل (الحجز لحساب متأكد) |
| GET · PUT · DELETE | `/api/{activities\|courses\|services}/{id}/reviews` (`/mine`) | Reviews (`ReviewTarget.Bookable`) |

**فلاتر الكتالوج العام:** `categoryId` (معاها الفئات اللي تحتها)، و `storeId`، و `search`، و `minPrice`/`maxPrice`، و `maxDurationMinutes`، و `deliveryMode`، و `area`، و `startsFrom` (للكورسات)، و `sort`.

## الداتا (schema `bookables`)
| الجدول | الحاجات المهمة |
|---|---|
| `bookables` | أعمدة الفلترة، و `content`/`details`/`media` jsonb، و `approval_*`، و xmin. Indexes: (store_id, kind)، و category_id، و search_text، و (kind, area_code)، و last_intake_on |
| `bookable_categories` | kind، و slug (unique مع kind)، و name، و parent |
| `booking_requests` | number (unique)، و (customer_id, idempotency_key) unique، و `options`/`status_log` jsonb، و unit_price/total |
| sequence `booking_number_seq` | بيبدأ من 100001 |

## الإعدادات
`Bookables:WhatsAppNumber`: لو فاضي بياخد `Commerce:WhatsAppNumber`.

`Bookables:MessageTemplates:{ar|en|ru}`: بيستخدم `{name}` و `{bookings}`.

`Bookables:RequestedExpiryHours`: الافتراضي 48.

`Platform:TimeZone`: IANA id، والافتراضي `Africa/Cairo`. لو الـ id مش معروف، التشغيل بيقف برسالة واضحة.

## اتنفذ بالترتيب
1. Capabilities
2. `Translations` في SharedKernel (المنتج بيستخدمه من غير ما سلوكه يتغير)
3. Domain + Details v1
4. Application
5. Infrastructure
6. Api + تسجيل في الـ host
7. الحجز
8. Reviews
9. اختبارات معمارية + 62 اختبار جديد

## المتبقي
- الـ migration، وبعدها اختبارات persistence و HTTP على Docker.
- رسالة 409 مخصوصة لحجزين بنفس المفتاح في نفس اللحظة.
