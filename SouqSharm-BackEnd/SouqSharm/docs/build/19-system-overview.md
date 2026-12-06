# 19 — نظرة على السيستم كله (الموديولات، الـ Endpoints، الداتا)

> اتحدّث 2026-12-06 على `feature/bookables` (موديول Bookables: `20-bookables.md`). الجداول اللي تحت اتولّدت من الـ Controllers نفسها.

## الشكل العام
Modular monolith على .NET 11 و PostgreSQL، وكل موديول ليه schema لوحده. الموديولات بتكلم بعض عن طريق Contracts بس، والـ Architecture tests بتتأكد من ده.

| الموديول | المشاريع | الـ schema | دوره |
|---|---|---|---|
| SharedKernel | SharedKernel، SharedKernel.Infrastructure | — | Result، والأخطاء، و Money و LocalizedText و LanguageCode، و Approval، و MediaItem، و IClock، والـ UoW، والـ transactions والأقفال |
| Api.Shared / Api | Api.Shared، Api (الـ host) | — | الأخطاء الموحدة، والـ JWT policies، والـ rate limits، والـ localization، والـ health، والـ OpenAPI |
| Identity | Domain، Application، Contracts، Infrastructure، Api | `identity` | حسابات العملاء والتجار والفريق، والدخول (JWT ES256 + refresh)، والجلسات، والـ OTP، والباسورد، والصلاحيات |
| NotificationCenter | Domain، Application، Infrastructure، Api | `notifications` | إشعارات جوه التطبيق، و Outbox دائم للإيميل والـ SMS، وقوالب بـ 3 لغات |
| Notifications | SharedServices.Notifications | — | مزودين الإرسال (log في التطوير، و smtp) |
| Storage | Application، Infrastructure، Api | `storage` | تخزين الصور كـ objects (مزود `local`)، وروابط موقّعة، وتنظيف |
| Stores | Domain، Application، Contracts، Infrastructure، Api | `stores` | المتاجر، وصاحبها، والبيانات والصور بموافقة، والفئات، والإعدادات، والحالات |
| Listings | Domain، Application، Contracts، Infrastructure، Api | `listings` | المنتجات (الـ variants والإضافات والصور)، والمخزون وسجله، والعروض، وفئات المنتجات، والكتالوج |
| Reviews | Domain، Application، Infrastructure، Api | `reviews` | تقييمات المتاجر والمنتجات والأنشطة والكورسات والخدمات + ملخص |
| Commerce | Domain، Application، Infrastructure، Api | `commerce` | السلة، والـ Checkout لطلب لكل متجر + WhatsApp، وحالات الطلب، وانتهاء الطلبات |
| Bookables | Domain، Application، Contracts، Infrastructure، Api | `bookables` | الأنشطة والكورسات والخدمات (تفاصيل jsonb بنسخة)، وفئاتها، وطلبات الحجز + WhatsApp |
| Audit | جوه SharedKernel.Infrastructure | `audit` | سجل التعديلات وأحداث الأمان |

## الصلاحيات
- **عام**: من غير دخول.
- **أي حساب داخل**: أي مستخدم معاه JWT.
- **عميل**: `account:individual`. **تاجر**: `account:merchant`. **متأكد**: `account:verified` (إيميل أو تليفون متأكد).
- **الفريق**: `account:staff` + صلاحية: `staff.manage`، `stores.manage`، `catalog.manage`، `stock.manage`، `moderation`، `orders.manage`، `users.manage`، `settings.manage`.

## كل الـ Endpoints (144 + 10 للمنصة والتطوير)

### Identity (20)

| Method | المسار | مين |
|---|---|---|
| POST | `/api/identity/auth/login` | عام |
| POST | `/api/identity/auth/refresh` | عام |
| POST | `/api/identity/auth/logout` | أي حساب داخل |
| POST | `/api/identity/auth/logout-all` | أي حساب داخل |
| GET | `/api/identity/me` | أي حساب داخل |
| POST | `/api/identity/password/forgot` | عام |
| POST | `/api/identity/password/reset` | عام |
| POST | `/api/identity/password/change` | أي حساب داخل |
| POST | `/api/identity/register/individual` | عام |
| POST | `/api/identity/register/merchant` | عام |
| GET | `/api/identity/sessions` | أي حساب داخل |
| DELETE | `/api/identity/sessions/{sessionId:guid}` | أي حساب داخل |
| GET | `/api/admin/staff` | فريق: `staff.manage` |
| POST | `/api/admin/staff` | فريق: `staff.manage` |
| PUT | `/api/admin/staff/{id:guid}/permissions` | فريق: `staff.manage` |
| GET | `/api/admin/me` | موظف |
| POST | `/api/identity/verification/email/send` | أي حساب داخل |
| POST | `/api/identity/verification/email/confirm` | أي حساب داخل |
| GET | `/.well-known/jwks.json` | عام |
| GET | `/.well-known/openid-configuration` | عام |

### NotificationCenter (4)

| Method | المسار | مين |
|---|---|---|
| GET | `/api/notifications` | أي حساب داخل |
| GET | `/api/notifications/unread-count` | أي حساب داخل |
| POST | `/api/notifications/{id:guid}/read` | أي حساب داخل |
| POST | `/api/notifications/read-all` | أي حساب داخل |

### Storage (4)

| Method | المسار | مين |
|---|---|---|
| POST | `/api/files` | تاجر |
| GET | `/api/files/mine` | تاجر |
| DELETE | `/api/files/{id:guid}` | تاجر |
| GET | `/api/files/content/{**key}` | عام |

### Stores (35)

| Method | المسار | مين |
|---|---|---|
| POST | `/api/admin/stores` | فريق: `stores.manage` |
| GET | `/api/admin/stores` | فريق: `stores.manage` |
| GET | `/api/admin/stores/review-queue` | فريق: `stores.manage` |
| GET | `/api/admin/stores/{id:guid}` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/owner` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/owner` | فريق: `stores.manage` |
| DELETE | `/api/admin/stores/{id:guid}/owner` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/activate` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/suspend` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/restore` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/close` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/suspend-with-owner` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/restore-with-owner` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/capabilities` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/360-media` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/category` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/currency` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/direct-contact` | فريق: `stores.manage` |
| PUT | `/api/admin/stores/{id:guid}/location` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/profile-revisions/{revisionId:guid}/approve` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/profile-revisions/{revisionId:guid}/reject` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/media/{mediaId:guid}/approve` | فريق: `stores.manage` |
| POST | `/api/admin/stores/{id:guid}/media/{mediaId:guid}/reject` | فريق: `stores.manage` |
| GET | `/api/merchant/store` | تاجر |
| PUT | `/api/merchant/store/profile` | تاجر |
| PUT | `/api/merchant/store/location` | تاجر |
| POST | `/api/merchant/store/media` | تاجر |
| PUT | `/api/merchant/store/media/{mediaId:guid}` | تاجر |
| DELETE | `/api/merchant/store/media/{mediaId:guid}` | تاجر |
| GET | `/api/admin/store-categories` | فريق: `stores.manage` |
| POST | `/api/admin/store-categories` | فريق: `stores.manage` |
| PUT | `/api/admin/store-categories/{id:guid}` | فريق: `stores.manage` |
| GET | `/api/store-categories` | عام |
| GET | `/api/stores` | عام |
| GET | `/api/stores/{id:guid}` | عام |

### Listings (36)

| Method | المسار | مين |
|---|---|---|
| GET | `/api/admin/products/pending` | فريق: `catalog.manage` |
| GET | `/api/admin/products/{id:guid}` | فريق: `catalog.manage` |
| POST | `/api/admin/products/{id:guid}/approve` | فريق: `catalog.manage` |
| POST | `/api/admin/products/{id:guid}/reject` | فريق: `catalog.manage` |
| GET | `/api/admin/offers/pending` | فريق: `catalog.manage` |
| POST | `/api/admin/offers/{id:guid}/approve` | فريق: `catalog.manage` |
| POST | `/api/admin/offers/{id:guid}/reject` | فريق: `catalog.manage` |
| GET | `/api/admin/product-categories` | فريق: `catalog.manage` |
| POST | `/api/admin/product-categories` | فريق: `catalog.manage` |
| PUT | `/api/admin/product-categories/{id:guid}` | فريق: `catalog.manage` |
| POST | `/api/admin/stores/{storeId:guid}/inventory-sync` | فريق: `stock.manage` |
| GET | `/api/products` | عام |
| GET | `/api/products/{id:guid}` | عام |
| GET | `/api/product-categories` | عام |
| GET | `/api/offers` | عام |
| POST | `/api/merchant/products` | تاجر |
| GET | `/api/merchant/products` | تاجر |
| GET | `/api/merchant/products/{id:guid}` | تاجر |
| PUT | `/api/merchant/products/{id:guid}` | تاجر |
| POST | `/api/merchant/products/{id:guid}/variants` | تاجر |
| PUT | `/api/merchant/products/{id:guid}/variants/{variantId:guid}` | تاجر |
| DELETE | `/api/merchant/products/{id:guid}/variants/{variantId:guid}` | تاجر |
| POST | `/api/merchant/products/{id:guid}/extras` | تاجر |
| PUT | `/api/merchant/products/{id:guid}/extras/{extraId:guid}` | تاجر |
| DELETE | `/api/merchant/products/{id:guid}/extras/{extraId:guid}` | تاجر |
| POST | `/api/merchant/products/{id:guid}/media` | تاجر |
| DELETE | `/api/merchant/products/{id:guid}/media` | تاجر |
| POST | `/api/merchant/products/{id:guid}/archive` | تاجر |
| POST | `/api/merchant/products/{id:guid}/unarchive` | تاجر |
| GET | `/api/merchant/products/{id:guid}/stock-movements` | تاجر |
| PUT | `/api/merchant/stock` | تاجر |
| POST | `/api/merchant/stock/import` | تاجر |
| GET | `/api/merchant/offers` | تاجر |
| POST | `/api/merchant/offers` | تاجر |
| PUT | `/api/merchant/offers/{id:guid}` | تاجر |
| DELETE | `/api/merchant/offers/{id:guid}` | تاجر |

### Reviews (5)

| Method | المسار | مين |
|---|---|---|
| GET | `/api/{stores\|products\|activities\|courses\|services}/{targetId:guid}/reviews` | عام |
| PUT | `/api/{stores\|products\|activities\|courses\|services}/{targetId:guid}/reviews/mine` | عميل |
| DELETE | `/api/{stores\|products\|activities\|courses\|services}/{targetId:guid}/reviews/mine` | عميل |
| GET | `/api/merchant/store/reviews` | تاجر |
| DELETE | `/api/admin/reviews/{id:guid}` | فريق: `moderation` |

### Commerce (12)

| Method | المسار | مين |
|---|---|---|
| GET | `/api/cart` | عميل |
| POST | `/api/cart/lines` | عميل |
| PUT | `/api/cart/lines/{lineId:guid}` | عميل |
| DELETE | `/api/cart/lines/{lineId:guid}` | عميل |
| POST | `/api/checkout` | عميل متأكد |
| GET | `/api/orders` | عميل |
| GET | `/api/orders/{id:guid}` | عميل |
| GET | `/api/merchant/orders` | تاجر |
| GET | `/api/merchant/orders/{id:guid}` | تاجر |
| GET | `/api/admin/order-requests` | فريق: `orders.manage` |
| GET | `/api/admin/order-requests/{id:guid}` | فريق: `orders.manage` |
| POST | `/api/admin/order-requests/{id:guid}/status` | فريق: `orders.manage` |

### Bookables (28)

| Method | المسار | مين |
|---|---|---|
| POST | `/api/merchant/{kind}` | تاجر (الـ capability) |
| GET | `/api/merchant/{kind}` | تاجر |
| GET | `/api/merchant/{kind}/{id:guid}` | تاجر |
| PUT | `/api/merchant/{kind}/{id:guid}` | تاجر |
| PUT | `/api/merchant/{kind}/{id:guid}/details` | تاجر |
| POST | `/api/merchant/{kind}/{id:guid}/media` | تاجر |
| DELETE | `/api/merchant/{kind}/{id:guid}/media` | تاجر |
| POST | `/api/merchant/{kind}/{id:guid}/archive` | تاجر |
| POST | `/api/merchant/{kind}/{id:guid}/unarchive` | تاجر |
| GET | `/api/merchant/bookings` | تاجر |
| GET | `/api/merchant/bookings/{id:guid}` | تاجر |
| GET | `/api/admin/bookables/pending` | فريق: `catalog.manage` |
| GET | `/api/admin/bookables/{id:guid}` | فريق: `catalog.manage` |
| POST | `/api/admin/bookables/{id:guid}/approve` | فريق: `catalog.manage` |
| POST | `/api/admin/bookables/{id:guid}/reject` | فريق: `catalog.manage` |
| GET | `/api/admin/bookable-categories` | فريق: `catalog.manage` |
| POST | `/api/admin/bookable-categories` | فريق: `catalog.manage` |
| PUT | `/api/admin/bookable-categories/{id:guid}` | فريق: `catalog.manage` |
| GET | `/api/admin/bookings` | فريق: `orders.manage` |
| GET | `/api/admin/bookings/{id:guid}` | فريق: `orders.manage` |
| POST | `/api/admin/bookings/{id:guid}/status` | فريق: `orders.manage` |
| GET | `/api/{kind}` | عام |
| GET | `/api/{kind}/{id:guid}` | عام |
| GET | `/api/{kind}/categories` | عام |
| POST | `/api/bookings` | عميل متأكد (`Idempotency-Key`) |
| GET | `/api/bookings` · `/api/bookings/{id:guid}` | عميل |
| POST | `/api/bookings/{id:guid}/cancel` | عميل |

`{kind}` = `activities` أو `courses` أو `services`.

### المنصة والتطوير (10)
| Method | المسار | مين |
|---|---|---|
| GET | `/` | عام |
| GET | `/health` · `/health/live` · `/health/ready` | عام |
| GET | `/openapi/v1.json` | عام (Development بس) |
| GET/POST | `/_diag/errors/exception` · `/_diag/errors/business` · `/_diag/prices` · `/_diag/messages` · `/_diag/limited` | Development بس |

## الجداول
| الـ schema | الجداول |
|---|---|
| `identity` | users، individuals، individual_addresses، job_seeker_profiles، merchants، staff_members، user_sessions، refresh_tokens، one_time_codes |
| `notifications` | notifications، outbox_messages |
| `audit` | audit_entries |
| `storage` | stored_objects |
| `stores` | store_categories، stores، store_memberships، store_profile_revisions، store_media، store_status_log |
| `listings` | product_categories، products، product_variants، product_extras، stock_movements، product_offers |
| `reviews` | reviews، rating_summaries |
| `commerce` | carts، cart_lines، order_requests، order_request_lines، order_status_log |
| `bookables` | bookables، bookable_categories، booking_requests (+ sequence booking_number_seq) |

**مهم:** الـ migrations لسه مش متعمولة (`feature/initial-migrations` مستني يتعمل تاني بعد شيل المتجر القديم وإضافة الجداول دي).

## المهام اللي بتشتغل في الخلفية
| المهمة | كل قد إيه | بتعمل إيه |
|---|---|---|
| `OutboxDispatcher` | باستمرار | بيبعت الإيميلات والرسايل، وبيعيد بعد 1/5/15/60/240 دقيقة |
| `NotificationCleanup` | يومياً | بيمسح الإشعارات المقروءة والرسايل اللي خلصت |
| `IdentityCleanup` | يومياً | بيمسح التوكنات والجلسات والأكواد القديمة، والتسجيلات المهجورة |
| `StorageCleanup` | كل ساعة | بيمسح الملفات اللي اتسابت أو محدش ربطها خلال 24 ساعة |
| `BookingExpiryJob` | كل 15 دقيقة | بيلغي طلبات الحجز اللي فضلت Requested أكتر من 48 ساعة |
| `OrderExpiryJob` | كل 15 دقيقة | بيلغي الطلبات اللي فضلت Requested أكتر من 48 ساعة، وبيرجّع المخزون |
| `StaffBootstrap` | مرة عند التشغيل | أول Admin لو مفيش موظفين |

## كتالوجات الأخطاء (en/ar/ru)
| الموديول | الإصدار | المفاتيح | البادئة |
|---|---|---|---|
| SharedKernel | 2.0.0 | 33 | GEN، SK، VAL |
| Identity | 2.0.0 | 48 | ID |
| NotificationCenter | 1.0.0 | 2 | NTF |
| Storage | 1.0.0 | 10 | STG |
| Stores | 1.3.0 | 35 | STR |
| Listings | 1.2.0 | 47 | LST |
| Reviews | 1.0.0 | 11 | REV |
| Commerce | 2.0.0 | 13 | COM |
| Bookables | 1.0.0 | 42 | BKB |

## الحالة
- **Build:** 55 مشروع، 0 أخطاء، 0 تحذيرات (Visual Studio).
- **الاختبارات:** 763 نجحوا، 0 فشلوا، 118 Skipped (اختبارات الداتابيز محتاجة Docker).
- **قرارات مقفولة:** التاجر بإيميل أو تليفون. اللغات من الإعدادات. صور المتجر بموافقة. التعليق جوه التقييم ومفيش رد للتاجر. تقدير العملة مقفول. الموقع من غير موافقة. الرجوع من الأرشيف Pending. حد الصورة 10 ميجا. الـ Checkout لحساب متأكد بس. موديول واحد `Bookables` للأنشطة والكورسات والخدمات، والحجز طلب → WhatsApp، والفريق بس هو اللي بيغيّر الحالة.

## الباقي
1. الـ **Migrations** لكل الـ schemas، وبعدها اختبارات HTTP المتكاملة.
2. مزود تخزين سحابي (S3 أو MinIO) و CDN.
3. مزود أسعار صرف (وبعده نرجّع التقدير).
4. مخزن الإعدادات (S2)، و `dotnet format`، وفحص الباكدجز في الـ CI.
5. بحث أسرع (`pg_trgm`) لما البيانات تكبر.
