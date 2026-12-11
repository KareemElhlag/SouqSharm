# خريطة تغطية الـEndpoints — داشبوردات SouqSharm Web (المرحلة 0)

> جُردت من كود الكنترولرز في الباك إند (سمات `Route`/`Http*`/`RequirePermission`/`Authorize`) عند `f1a5a69`، لا من نسخة OpenAPI قديمة.
> الحالة بعد إغلاق مراحل Admin وVendor وOnboarding/Auth: كل Admin ‏(63) وVendor ‏(34) والإشعارات المشتركة (4) وAuth القابلة للشاشات (15 من 17) لها شاشات حقيقية. الـ2 الباقيان في Auth هما مستندا اكتشاف عامان للخدمات (JWKS/OpenID) وليسا شاشات مستخدم.

## الأرقام الإجمالية

| التصنيف                                                                                                                           |   العدد |
| --------------------------------------------------------------------------------------------------------------------------------- | ------: |
| Admin                                                                                                                             |      63 |
| Vendor                                                                                                                            |      34 |
| عميل-عام                                                                                                                          |      18 |
| Auth-Onboarding                                                                                                                   |      17 |
| مشترك (إشعارات)                                                                                                                   |       4 |
| داخلي-Health                                                                                                                      |       5 |
| Bookables مؤجل                                                                                                                    |      29 |
| **مجموع Endpoints الكنترولرز**                                                                                                    | **170** |
| خارج الكنترولرز: `GET /` + `GET /health` + `GET /health/live` + `GET /health/ready` + OpenAPI + SignalR hub `/hubs/notifications` |       6 |

قبل مرحلة Admin: المغطى فعليًا في الويب = تسجيل الدخول والجلسة (`login`/`me`/`logout`/`refresh`) + `GET /api/admin/me` + `GET /api/admin/stores` = **6 من 170**.
بعد مرحلة Admin: المغطى في الويب = **71 من 170** (6 قبلها + 65 جديدة: 61 Admin متبقية + 4 إشعارات).
بعد مرحلة Vendor: المغطى في الويب = **106 من 170** (71 + 34 Vendor + 1 مساعد: `GET /api/product-categories` العامة تُستخدم منتقي تصنيف في إنشاء/تعديل منتج التاجر). المتبقي: Auth-Onboarding ‏13 غير المغطاة وعميل-عام 17 وداخلي 5 وBookables مؤجل 29.
بعد مرحلة Onboarding/Auth: المغطى في الويب = **117 من 170** (106 + 11 Auth: تسجيل فرد/تاجر، تأكيد إيميل إرسال/تأكيد، نسيت/تصفير/تغيير كلمة سر، بروفايل، جلسات قائمة/إنهاء، logout-all). المتبقي: اكتشاف عام 2 (JWKS/OpenID — مستندات آلة للخدمات، ليست شاشات) وعميل-عام 17 وداخلي 5 وBookables مؤجل 29.

## فجوات باك إند معروفة قبل البناء

- **مراجعة تعديل بروفايل المتجر**: `StoreDetailsResponse` يعيد `pendingRevisionId` فقط، ولا يعيد نصوص التعديل المنتظر (الاسم/الوصف بلغة المصدر)، بينما الاعتماد يطلب إرسال الترجمات كاملة. الشاشة ستعرض النموذج قابلًا للتحرير مبدئيًا من النصوص المعتمدة الحالية مع تنبيه صريح، والفجوة: لا يوجد Endpoint/حقل لقراءة محتوى الـrevision المنتظر قبل اعتماده.
- **العروض**: `OfferListItem` لا يحمل اسم المنتج ولا اسم المتجر (Ids فقط) ولا يوجد `GET /api/admin/offers/{id}`؛ الشاشة تعرض الـIds مع رابط للمنتج، والفجوة موثقة هنا بدل اختراع بيانات.
- **مزامنة المخزون**: `POST /api/admin/stores/{id}/inventory-sync` يطلب اسم `source` حرًا، ولا يوجد Endpoint يسرد مصادر المخزون المسجلة؛ الشاشة تطلب الاسم نصيًا كما هو في العقد.
- **إعدادات متجر التاجر**: لا Endpoint للمالك لتعديل القدرات/العملة/التواصل المباشر/ظهور العنوان/360 (كلها Admin فقط)؛ شاشة «متجري» تعرضها للقراءة فقط مع تنبيه صريح. للمالك فقط: البروفايل (طلب اعتماد)، الموقع (فوري)، والميديا (طلب اعتماد).
- **طلبات وتقييمات التاجر للقراءة فقط**: لا Endpoint لتغيير حالة طلب أو الرد على تقييم من حساب التاجر (الفريق يحرّك الطلبات)؛ الشاشات تعرض ذلك صراحة ولا تخترع إجراءً.
- **عروض التاجر**: `OfferListItem` بلا اسم منتج؛ الشاشة تحلّ الاسم من منتجات التاجر (أول صفحة) وتربط بصفحة المنتج، والاسم يظهر Id إن لم يكن في الصفحة.
- **إعدادات المنصة**: قوالب رسائل الحجز (`bookingMessageTemplates`) جزء من عقد الإعدادات لكن الحجز مؤجل؛ تُعرض للقراءة فقط ولا تُحرَّر في هذه المرحلة.

## Admin (63)

| Endpoint                                                                       | الصلاحية        | الشاشة                                         | الحالة              |
| ------------------------------------------------------------------------------ | --------------- | ---------------------------------------------- | ------------------- |
| `GET /api/admin/audit`                                                         | audit.read      | Admin: سجل التدقيق `/audit`                    | موجود — مرحلة Admin |
| `GET /api/admin/settings`                                                      | settings.manage | Admin: إعدادات المنصة `/settings`              | موجود — مرحلة Admin |
| `PUT /api/admin/settings`                                                      | settings.manage | Admin: إعدادات المنصة `/settings`              | موجود — مرحلة Admin |
| `GET /api/admin/dashboard/summary`                                             | staff           | Admin: الرئيسية `/`                            | موجود — مرحلة Admin |
| `GET /api/admin/dashboard/products-by-store`                                   | catalog.manage  | Admin: الرئيسية `/`                            | موجود — مرحلة Admin |
| `GET /api/admin/order-requests`                                                | orders.manage   | Admin: الطلبات `/orders`                       | موجود — مرحلة Admin |
| `GET /api/admin/order-requests/{id:guid}`                                      | orders.manage   | Admin: تفاصيل الطلب `/orders/:id`              | موجود — مرحلة Admin |
| `POST /api/admin/order-requests/{id:guid}/status`                              | orders.manage   | Admin: تفاصيل الطلب `/orders/:id`              | موجود — مرحلة Admin |
| `GET /api/admin/users`                                                         | users.manage    | Admin: المستخدمون `/users`                     | موجود — مرحلة Admin |
| `GET /api/admin/users/{id:guid}`                                               | users.manage    | Admin: تفاصيل المستخدم `/users/:id`            | موجود — مرحلة Admin |
| `POST /api/admin/users/{id:guid}/suspend`                                      | users.manage    | Admin: تفاصيل المستخدم `/users/:id`            | موجود — مرحلة Admin |
| `POST /api/admin/users/{id:guid}/restore`                                      | users.manage    | Admin: تفاصيل المستخدم `/users/:id`            | موجود — مرحلة Admin |
| `POST /api/admin/users/{id:guid}/close`                                        | users.manage    | Admin: تفاصيل المستخدم `/users/:id`            | موجود — مرحلة Admin |
| `GET /api/admin/staff`                                                         | staff.manage    | Admin: الستاف والصلاحيات `/staff`              | موجود — مرحلة Admin |
| `POST /api/admin/staff`                                                        | staff.manage    | Admin: الستاف والصلاحيات `/staff`              | موجود — مرحلة Admin |
| `PUT /api/admin/staff/{id:guid}/permissions`                                   | staff.manage    | Admin: الستاف والصلاحيات `/staff`              | موجود — مرحلة Admin |
| `POST /api/admin/staff/{id:guid}/terminate`                                    | staff.manage    | Admin: الستاف والصلاحيات `/staff`              | موجود — مرحلة Admin |
| `POST /api/admin/staff/{id:guid}/reactivate`                                   | staff.manage    | Admin: الستاف والصلاحيات `/staff`              | موجود — مرحلة Admin |
| `GET /api/admin/me`                                                            | staff           | Admin: جلسة الستاف وصلاحياته (shell)           | موجود               |
| `GET /api/admin/products/pending`                                              | catalog.manage  | Admin: المنتجات `/products`                    | موجود — مرحلة Admin |
| `GET /api/admin/products`                                                      | catalog.manage  | Admin: المنتجات `/products`                    | موجود — مرحلة Admin |
| `GET /api/admin/products/{id:guid}`                                            | catalog.manage  | Admin: تفاصيل المنتج `/products/:id`           | موجود — مرحلة Admin |
| `POST /api/admin/products/{id:guid}/approve`                                   | catalog.manage  | Admin: تفاصيل المنتج `/products/:id`           | موجود — مرحلة Admin |
| `POST /api/admin/products/{id:guid}/reject`                                    | catalog.manage  | Admin: تفاصيل المنتج `/products/:id`           | موجود — مرحلة Admin |
| `GET /api/admin/offers/pending`                                                | catalog.manage  | Admin: العروض `/offers`                        | موجود — مرحلة Admin |
| `GET /api/admin/offers`                                                        | catalog.manage  | Admin: العروض `/offers`                        | موجود — مرحلة Admin |
| `POST /api/admin/offers/{id:guid}/approve`                                     | catalog.manage  | Admin: العروض `/offers`                        | موجود — مرحلة Admin |
| `POST /api/admin/offers/{id:guid}/reject`                                      | catalog.manage  | Admin: العروض `/offers`                        | موجود — مرحلة Admin |
| `GET /api/admin/product-categories`                                            | catalog.manage  | Admin: تصنيفات المنتجات `/product-categories`  | موجود — مرحلة Admin |
| `POST /api/admin/product-categories`                                           | catalog.manage  | Admin: تصنيفات المنتجات `/product-categories`  | موجود — مرحلة Admin |
| `PUT /api/admin/product-categories/{id:guid}`                                  | catalog.manage  | Admin: تصنيفات المنتجات `/product-categories`  | موجود — مرحلة Admin |
| `POST /api/admin/stores/{storeId:guid}/inventory-sync`                         | stock.manage    | Admin: تفاصيل المتجر — مزامنة المخزون          | موجود — مرحلة Admin |
| `GET /api/admin/reviews`                                                       | moderation      | Admin: إشراف التقييمات `/reviews`              | موجود — مرحلة Admin |
| `DELETE /api/admin/reviews/{id:guid}`                                          | moderation      | Admin: إشراف التقييمات `/reviews`              | موجود — مرحلة Admin |
| `GET /api/admin/merchants`                                                     | stores.manage   | Admin: اختيار مالك المتجر (داخل تفاصيل المتجر) | موجود — مرحلة Admin |
| `POST /api/admin/stores`                                                       | stores.manage   | Admin: إنشاء متجر (داخل قائمة المتاجر)         | موجود — مرحلة Admin |
| `GET /api/admin/stores`                                                        | stores.manage   | Admin: قائمة المتاجر `/stores`                 | موجود               |
| `GET /api/admin/stores/review-queue`                                           | stores.manage   | Admin: قائمة مراجعة المتاجر `/stores/review`   | موجود — مرحلة Admin |
| `GET /api/admin/stores/{id:guid}`                                              | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/owner`                                       | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/owner`                                        | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `DELETE /api/admin/stores/{id:guid}/owner`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/activate`                                    | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/suspend`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/restore`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/close`                                       | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/suspend-with-owner`                          | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/restore-with-owner`                          | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/capabilities`                                 | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/360-media`                                    | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/category`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/currency`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/direct-contact`                               | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/location`                                     | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/address-visibility`                           | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `PUT /api/admin/stores/{id:guid}/profile`                                      | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/profile-revisions/{revisionId:guid}/approve` | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/profile-revisions/{revisionId:guid}/reject`  | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/media/{mediaId:guid}/approve`                | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `POST /api/admin/stores/{id:guid}/media/{mediaId:guid}/reject`                 | stores.manage   | Admin: تفاصيل المتجر `/stores/:id`             | موجود — مرحلة Admin |
| `GET /api/admin/store-categories`                                              | stores.manage   | Admin: تصنيفات المتاجر `/store-categories`     | موجود — مرحلة Admin |
| `POST /api/admin/store-categories`                                             | stores.manage   | Admin: تصنيفات المتاجر `/store-categories`     | موجود — مرحلة Admin |
| `PUT /api/admin/store-categories/{id:guid}`                                    | stores.manage   | Admin: تصنيفات المتاجر `/store-categories`     | موجود — مرحلة Admin |

## مشترك (إشعارات) (4)

| Endpoint                                 | الصلاحية | الشاشة                                     | الحالة              |
| ---------------------------------------- | -------- | ------------------------------------------ | ------------------- |
| `GET /api/notifications`                 | مصادق    | Admin + Vendor: الإشعارات `/notifications` | موجود — مرحلة Admin |
| `GET /api/notifications/unread-count`    | مصادق    | Admin + Vendor: الإشعارات `/notifications` | موجود — مرحلة Admin |
| `POST /api/notifications/{id:guid}/read` | مصادق    | Admin + Vendor: الإشعارات `/notifications` | موجود — مرحلة Admin |
| `POST /api/notifications/read-all`       | مصادق    | Admin + Vendor: الإشعارات `/notifications` | موجود — مرحلة Admin |

## Vendor (34)

| Endpoint                                                            | الصلاحية | الشاشة                                                         | الحالة               |
| ------------------------------------------------------------------- | -------- | -------------------------------------------------------------- | -------------------- |
| `GET /api/merchant/dashboard/summary`                               | merchant | Vendor: الرئيسية `/`                                           | موجود — مرحلة Vendor |
| `GET /api/merchant/orders`                                          | merchant | Vendor: طلباتي `/orders` (قراءة فقط)                           | موجود — مرحلة Vendor |
| `GET /api/merchant/orders/{id:guid}`                                | merchant | Vendor: تفاصيل الطلب `/orders/:id` (قراءة فقط)                 | موجود — مرحلة Vendor |
| `POST /api/merchant/products`                                       | merchant | Vendor: منتجاتي — إنشاء `/products`                            | موجود — مرحلة Vendor |
| `GET /api/merchant/products`                                        | merchant | Vendor: منتجاتي `/products`                                    | موجود — مرحلة Vendor |
| `GET /api/merchant/products/{id:guid}`                              | merchant | Vendor: تفاصيل المنتج `/products/:id`                          | موجود — مرحلة Vendor |
| `PUT /api/merchant/products/{id:guid}`                              | merchant | Vendor: تفاصيل المنتج — تعديل `/products/:id`                  | موجود — مرحلة Vendor |
| `POST /api/merchant/products/{id:guid}/variants`                    | merchant | Vendor: تفاصيل المنتج — Variants                               | موجود — مرحلة Vendor |
| `PUT /api/merchant/products/{id:guid}/variants/{variantId:guid}`    | merchant | Vendor: تفاصيل المنتج — Variants                               | موجود — مرحلة Vendor |
| `DELETE /api/merchant/products/{id:guid}/variants/{variantId:guid}` | merchant | Vendor: تفاصيل المنتج — Variants                               | موجود — مرحلة Vendor |
| `POST /api/merchant/products/{id:guid}/extras`                      | merchant | Vendor: تفاصيل المنتج — Extras                                 | موجود — مرحلة Vendor |
| `PUT /api/merchant/products/{id:guid}/extras/{extraId:guid}`        | merchant | Vendor: تفاصيل المنتج — Extras                                 | موجود — مرحلة Vendor |
| `DELETE /api/merchant/products/{id:guid}/extras/{extraId:guid}`     | merchant | Vendor: تفاصيل المنتج — Extras                                 | موجود — مرحلة Vendor |
| `POST /api/merchant/products/{id:guid}/media`                       | merchant | Vendor: تفاصيل المنتج — ميديا (رفع ثم ربط)                     | موجود — مرحلة Vendor |
| `DELETE /api/merchant/products/{id:guid}/media`                     | merchant | Vendor: تفاصيل المنتج — ميديا                                  | موجود — مرحلة Vendor |
| `POST /api/merchant/products/{id:guid}/archive`                     | merchant | Vendor: تفاصيل المنتج — أرشفة                                  | موجود — مرحلة Vendor |
| `POST /api/merchant/products/{id:guid}/unarchive`                   | merchant | Vendor: تفاصيل المنتج — إرجاع من الأرشيف                       | موجود — مرحلة Vendor |
| `GET /api/merchant/products/{id:guid}/stock-movements`              | merchant | Vendor: تفاصيل المنتج — سجل المخزون                            | موجود — مرحلة Vendor |
| `PUT /api/merchant/stock`                                           | merchant | Vendor: المخزون `/stock` + تفاصيل المنتج                       | موجود — مرحلة Vendor |
| `POST /api/merchant/stock/import`                                   | merchant | Vendor: المخزون — استيراد CSV `/stock`                         | موجود — مرحلة Vendor |
| `GET /api/merchant/offers`                                          | merchant | Vendor: عروضي `/offers`                                        | موجود — مرحلة Vendor |
| `POST /api/merchant/offers`                                         | merchant | Vendor: عروضي — إنشاء `/offers`                                | موجود — مرحلة Vendor |
| `PUT /api/merchant/offers/{id:guid}`                                | merchant | Vendor: عروضي — تعديل `/offers`                                | موجود — مرحلة Vendor |
| `DELETE /api/merchant/offers/{id:guid}`                             | merchant | Vendor: عروضي — إلغاء `/offers`                                | موجود — مرحلة Vendor |
| `GET /api/merchant/store/reviews`                                   | merchant | Vendor: تقييماتي `/reviews` (قراءة فقط)                        | موجود — مرحلة Vendor |
| `GET /api/merchant/store`                                           | merchant | Vendor: متجري `/store`                                         | موجود — مرحلة Vendor |
| `PUT /api/merchant/store/profile`                                   | merchant | Vendor: متجري — طلب تعديل بروفايل `/store`                     | موجود — مرحلة Vendor |
| `PUT /api/merchant/store/location`                                  | merchant | Vendor: متجري — الموقع `/store`                                | موجود — مرحلة Vendor |
| `POST /api/merchant/store/media`                                    | merchant | Vendor: متجري — إضافة صورة `/store`                            | موجود — مرحلة Vendor |
| `PUT /api/merchant/store/media/{mediaId:guid}`                      | merchant | Vendor: متجري — استبدال صورة `/store`                          | موجود — مرحلة Vendor |
| `DELETE /api/merchant/store/media/{mediaId:guid}`                   | merchant | Vendor: متجري — حذف صورة `/store`                              | موجود — مرحلة Vendor |
| `POST /api/files`                                                   | merchant | Vendor: ملفاتي — رفع `/files` (+ رفع داخل ميديا المتجر/المنتج) | موجود — مرحلة Vendor |
| `GET /api/files/mine`                                               | merchant | Vendor: ملفاتي `/files`                                        | موجود — مرحلة Vendor |
| `DELETE /api/files/{id:guid}`                                       | merchant | Vendor: ملفاتي — حذف `/files`                                  | موجود — مرحلة Vendor |

## عميل-عام (18)

| Endpoint                               | الصلاحية   | الشاشة                                              | الحالة                       |
| -------------------------------------- | ---------- | --------------------------------------------------- | ---------------------------- |
| `GET /api/cart`                        | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `POST /api/cart/lines`                 | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `PUT /api/cart/lines/{lineId:guid}`    | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `DELETE /api/cart/lines/{lineId:guid}` | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `POST /api/checkout`                   | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/orders`                      | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/orders/{id:guid}`            | individual | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/products`                    | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/products/{id:guid}`          | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/product-categories`          | عام        | Vendor: منتقي تصنيف المنتج (مساعد) + واجهة عميل/عام | موجود — مرحلة Vendor (مساعد) |
| `GET /api/offers`                      | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/{target:regex(^(stores       | products   | activities                                          | courses                      | services)$)}/{targetId:guid}/reviews`      | عام        | واجهة عميل/عام (موبايل أو موقع عام) | غير داشبورد |
| `PUT /api/{target:regex(^(stores       | products   | activities                                          | courses                      | services)$)}/{targetId:guid}/reviews/mine` | individual | واجهة عميل/عام (موبايل أو موقع عام) | غير داشبورد |
| `DELETE /api/{target:regex(^(stores    | products   | activities                                          | courses                      | services)$)}/{targetId:guid}/reviews/mine` | individual | واجهة عميل/عام (موبايل أو موقع عام) | غير داشبورد |
| `GET /api/store-categories`            | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/stores`                      | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/stores/{id:guid}`            | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |
| `GET /api/files/content/{**key}`       | عام        | واجهة عميل/عام (موبايل أو موقع عام)                 | غير داشبورد                  |

## Auth-Onboarding (17)

| Endpoint                                         | الصلاحية   | الشاشة                                                        | الحالة                                    |
| ------------------------------------------------ | ---------- | ------------------------------------------------------------- | ----------------------------------------- |
| `POST /api/identity/auth/login`                  | عام        | Onboarding: تسجيل الدخول + جلسة النقل (refresh single-flight) | موجود                                     |
| `POST /api/identity/auth/refresh`                | عام        | Onboarding: تسجيل الدخول + جلسة النقل (refresh single-flight) | موجود                                     |
| `POST /api/identity/auth/logout`                 | مصادق      | Onboarding: تسجيل الدخول + جلسة النقل (refresh single-flight) | موجود                                     |
| `POST /api/identity/auth/logout-all`             | مصادق      | Onboarding: حسابي — تسجيل الخروج من كل مكان                   | موجود                                     |
| `GET /api/identity/me`                           | مصادق      | Onboarding: تسجيل الدخول + جلسة النقل (refresh single-flight) | موجود                                     |
| `PUT /api/identity/me/profile`                   | individual | Onboarding: حسابي — البروفايل (فرد)                           | موجود                                     |
| `POST /api/identity/password/forgot`             | عام        | Onboarding: نسيت كلمة السر                                    | موجود                                     |
| `POST /api/identity/password/reset`              | عام        | Onboarding: تصفير كلمة السر بالكود                            | موجود                                     |
| `POST /api/identity/password/change`             | مصادق      | Onboarding: حسابي — تغيير كلمة السر                           | موجود                                     |
| `POST /api/identity/register/individual`         | عام        | Onboarding: إنشاء حساب عميل                                   | موجود                                     |
| `POST /api/identity/register/merchant`           | عام        | Onboarding: إنشاء حساب تاجر                                   | موجود                                     |
| `GET /api/identity/sessions`                     | مصادق      | Onboarding: حسابي — الأجهزة المسجلة                           | موجود                                     |
| `DELETE /api/identity/sessions/{sessionId:guid}` | مصادق      | Onboarding: حسابي — إنهاء جلسة                                | موجود                                     |
| `POST /api/identity/verification/email/send`     | مصادق      | Onboarding: حسابي — إرسال كود تأكيد الإيميل                   | موجود                                     |
| `POST /api/identity/verification/email/confirm`  | مصادق      | Onboarding: حسابي — تأكيد الإيميل                             | موجود                                     |
| `GET /.well-known/jwks.json`                     | عام        | — (مستند اكتشاف عام للخدمات)                                  | غير شاشة — مفاتيح عامة للتحقق من التوكنات |
| `GET /.well-known/openid-configuration`          | عام        | — (مستند اكتشاف عام للخدمات)                                  | غير شاشة — بيانات مصدر التوكنات           |

## داخلي-Health (5)

| Endpoint                      | الصلاحية | الشاشة | الحالة                    |
| ----------------------------- | -------- | ------ | ------------------------- |
| `GET /_diag/errors/exception` | عام      | —      | غير داشبورد (تشخيص/داخلي) |
| `GET /_diag/errors/business`  | عام      | —      | غير داشبورد (تشخيص/داخلي) |
| `POST /_diag/prices`          | عام      | —      | غير داشبورد (تشخيص/داخلي) |
| `GET /_diag/messages`         | عام      | —      | غير داشبورد (تشخيص/داخلي) |
| `GET /_diag/limited`          | عام      | —      | غير داشبورد (تشخيص/داخلي) |

## Bookables مؤجل (29)

| Endpoint                                       | الصلاحية       | الشاشة                            | الحالة                        |
| ---------------------------------------------- | -------------- | --------------------------------- | ----------------------------- |
| `GET /api/admin/bookables/pending`             | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/admin/bookables`                     | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/admin/bookables/{id:guid}`           | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/admin/bookables/{id:guid}/approve`  | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/admin/bookables/{id:guid}/reject`   | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/admin/bookable-categories`           | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/admin/bookable-categories`          | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `PUT /api/admin/bookable-categories/{id:guid}` | catalog.manage | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/admin/bookings`                      | orders.manage  | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/admin/bookings/{id:guid}`            | orders.manage  | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/admin/bookings/{id:guid}/status`    | orders.manage  | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/{kind:regex(^(activities             | courses        | services)$)}`                     | عام                           | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/{kind:regex(^(activities             | courses        | services)$)}/{id:guid}`           | عام                           | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/{kind:regex(^(activities             | courses        | services)$)}/categories`          | عام                           | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/bookings`                           | verified       | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/bookings`                            | individual     | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/bookings/{id:guid}`                  | individual     | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/bookings/{id:guid}/cancel`          | individual     | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/merchant/{kind:regex(^(activities   | courses        | services)$)}`                     | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/merchant/{kind:regex(^(activities    | courses        | services)$)}`                     | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/merchant/{kind:regex(^(activities    | courses        | services)$)}/{id:guid}`           | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `PUT /api/merchant/{kind:regex(^(activities    | courses        | services)$)}/{id:guid}`           | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `PUT /api/merchant/{kind:regex(^(activities    | courses        | services)$)}/{id:guid}/details`   | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/merchant/{kind:regex(^(activities   | courses        | services)$)}/{id:guid}/media`     | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `DELETE /api/merchant/{kind:regex(^(activities | courses        | services)$)}/{id:guid}/media`     | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/merchant/{kind:regex(^(activities   | courses        | services)$)}/{id:guid}/archive`   | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `POST /api/merchant/{kind:regex(^(activities   | courses        | services)$)}/{id:guid}/unarchive` | merchant                      | —   | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/merchant/bookings`                   | merchant       | —                                 | مؤجل بقرار KaRim لمرحلة التيم |
| `GET /api/merchant/bookings/{id:guid}`         | merchant       | —                                 | مؤجل بقرار KaRim لمرحلة التيم |

## خارج الكنترولرز

| Endpoint                                               | الشاشة                                                 | الحالة                                                   |
| ------------------------------------------------------ | ------------------------------------------------------ | -------------------------------------------------------- |
| `GET /`                                                | —                                                      | غير داشبورد                                              |
| `GET /health`، `GET /health/live`، `GET /health/ready` | —                                                      | غير داشبورد (Health)                                     |
| OpenAPI (`MapOpenApi`)                                 | —                                                      | غير داشبورد (توثيق)                                      |
| SignalR `/hubs/notifications`                          | عميل SignalR في Admin وVendor (packages/notifications) | موجود — دفع لحظي + مزامنة REST عند الاتصال/إعادة الاتصال |
