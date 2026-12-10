# تقرير الـ Endpoints والجاهزية للإنتاج — SouqSharm Backend

**التاريخ:** 2026-12-07 · **الفرع:** `feature/profile-settings` (من `feature/notifications-users`) · **آخر تحديث:** بروفايل العميل + إعدادات المنصة + لوحات الملخص · **المصدر:** الكود نفسه (Controllers + Handlers + Domain + appsettings + CI + Docker).

> القاعدة في التقرير ده: أي معلومة مش ظاهرة في الكود مكتوب جنبها **غير مؤكد**. الأوصاف الإنجليزي في الجداول هي نفس الـ `EndpointSummary` اللي بقت ظاهرة في Swagger.

## ملخص سريع

- عدد الـ endpoints: **176** (170 action في الـ Controllers + 6 مسارات منصة: `/`، 3 health، OpenAPI، Swagger). منهم 5 تشخيص (`/_diag`) شغالين في Development بس ومخفيين من Swagger.
- كل action بقى ليه `EndpointSummary` + `EndpointDescription` + `ProducesResponseType` لكل الأكواد الممكنة، واختبار معماري جديد `EndpointDocumentationTests` بيفشل لو endpoint جديد من غير Summary/Description (مكتوب ومش متشغّل حسب الطلب).
- الأدوار: `Anonymous` (ضيف)، `Signed in` (أي حساب)، `Individual` (عميل)، `Verified` (عميل مأكد الإيميل)، `Merchant` (تاجر)، `Staff: <permission>` (الفريق بصلاحية).
- 401 = مش مسجّل دخول، 403 = الدور/الصلاحية غلط، 409 = تعارض حالة أو نسخة، 429 = Rate limit.

## 1) الـ Endpoints لكل موديول

### الهوية والحسابات (Identity) — 28

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/admin/users` | Staff: users.manage | List customer and merchant accounts. | 200, 400, 401, 403 |
| GET | `/api/admin/users/{id}` | Staff: users.manage | Get one customer or merchant account (a customer's saved addresses, staff only). | 200, 401, 403, 404 |
| POST | `/api/admin/users/{id}/suspend` | Staff: users.manage | Suspend an account with a reason. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/users/{id}/restore` | Staff: users.manage | Restore a suspended account; its held requests go back unless their store is still suspended. | 204, 401, 403, 404, 409 |
| POST | `/api/admin/users/{id}/close` | Staff: users.manage | Close an account for good. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/identity/auth/login` | Anonymous | Sign in with email or phone and password. | 200, 400, 401, 403, 429 |
| POST | `/api/identity/auth/refresh` | Anonymous | Exchange a refresh token for a new token pair. | 200, 401, 409 |
| POST | `/api/identity/auth/logout` | Signed in | End the current session. | 204, 401 |
| POST | `/api/identity/auth/logout-all` | Signed in | End every session of the account. | 204, 401 |
| GET | `/api/identity/me` | Signed in | Get the signed-in account. | 200, 401 |
| PUT | `/api/identity/me/profile` | Individual | Update my customer profile. | 200, 400, 401, 403, 404 |
| POST | `/api/identity/password/forgot` | Anonymous | Request a password reset code. | 202, 400, 429 |
| POST | `/api/identity/password/reset` | Anonymous | Reset the password with the received code. | 204, 400, 429 |
| POST | `/api/identity/password/change` | Signed in | Change the password of the signed-in account. | 204, 400, 401, 429 |
| POST | `/api/identity/register/individual` | Anonymous | Register a personal (customer) account. | 201, 400, 409, 429 |
| POST | `/api/identity/register/merchant` | Anonymous | Register a merchant account. | 201, 400, 409, 429 |
| GET | `/api/identity/sessions` | Signed in | List the account's sessions (devices). | 200, 401 |
| DELETE | `/api/identity/sessions/{sessionId}` | Signed in | End one session of the account. | 204, 401, 404 |
| GET | `/api/admin/staff` | Staff: staff.manage | List staff accounts. | 200, 401, 403 |
| POST | `/api/admin/staff` | Staff: staff.manage | Create a staff account. | 201, 400, 401, 403, 409 |
| PUT | `/api/admin/staff/{id}/permissions` | Staff: staff.manage | Replace a staff member's permissions. | 204, 400, 401, 403, 404 |
| POST | `/api/admin/staff/{id}/terminate` | Staff: staff.manage | Terminate a staff member (sessions end, sign-in refused, history kept). | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/staff/{id}/reactivate` | Staff: staff.manage | Reactivate a terminated staff member (a fresh sign-in is needed). | 204, 401, 403, 404, 409 |
| GET | `/api/admin/me` | Staff | Get the signed-in staff member. | 200, 401, 403 |
| POST | `/api/identity/verification/email/send` | Signed in | Send an email verification code. | 204, 401, 409, 429 |
| POST | `/api/identity/verification/email/confirm` | Signed in | Confirm the email with the received code. | 204, 400, 401, 429 |
| GET | `/.well-known/jwks.json` | Anonymous | Get the public signing keys (JWKS). | 200 |
| GET | `/.well-known/openid-configuration` | Anonymous | Get the token issuer metadata. | 200 |

### المتاجر (Stores) — 38

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/admin/merchants` | Staff: stores.manage | Search merchant accounts, e.g. those not linked to a store yet. | 200, 401, 403 |
| POST | `/api/admin/stores` | Staff: stores.manage | Create a store (Draft). | 201, 400, 401, 403 |
| GET | `/api/admin/stores` | Staff: stores.manage | List stores for the team (exact `number=SS-…` for linking). | 200, 400, 401, 403 |
| GET | `/api/admin/stores/review-queue` | Staff: stores.manage | List store items waiting for review. | 200, 401, 403 |
| GET | `/api/admin/stores/{id}` | Staff: stores.manage | Get one store with everything the team sees. | 200, 401, 403, 404 |
| POST | `/api/admin/stores/{id}/owner` | Staff: stores.manage | Link a merchant account to the store as its owner. | 204, 400, 401, 403, 404, 409 |
| PUT | `/api/admin/stores/{id}/owner` | Staff: stores.manage | Hand the store to another merchant account. | 204, 400, 401, 403, 404, 409 |
| DELETE | `/api/admin/stores/{id}/owner` | Staff: stores.manage | Remove the store's owner. | 204, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/activate` | Staff: stores.manage | Activate a Draft store (go live). | 204, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/suspend` | Staff: stores.manage | Suspend an Active store. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/restore` | Staff: stores.manage | Restore a Suspended store; its held requests go back unless their buyer is still suspended. | 204, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/close` | Staff: stores.manage | Close a store for good. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/suspend-with-owner` | Staff: stores.manage | Suspend the store and its owner's account together. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/restore-with-owner` | Staff: stores.manage | Restore the store and its owner's account together; the store's held requests go back unless their buyer is still suspended. | 204, 401, 403, 404, 409 |
| PUT | `/api/admin/stores/{id}/capabilities` | Staff: stores.manage | Set what the store may publish. | 204, 400, 401, 403, 404 |
| PUT | `/api/admin/stores/{id}/360-media` | Staff: stores.manage | Allow or forbid 360° photos for the store. | 204, 401, 403, 404 |
| PUT | `/api/admin/stores/{id}/category` | Staff: stores.manage | Move the store to another category. | 204, 400, 401, 403, 404 |
| PUT | `/api/admin/stores/{id}/currency` | Staff: stores.manage | Change the store currency. | 204, 400, 401, 403, 404, 409 |
| PUT | `/api/admin/stores/{id}/direct-contact` | Staff: stores.manage | Set or clear the store's direct contact. | 204, 400, 401, 403, 404 |
| PUT | `/api/admin/stores/{id}/location` | Staff: stores.manage | Set or clear the store location. | 204, 400, 401, 403, 404 |
| PUT | `/api/admin/stores/{id}/address-visibility` | Staff: stores.manage | Publish or hide the store's written address. | 204, 400, 401, 403, 404, 409 |
| PUT | `/api/admin/stores/{id}/profile` | Staff: stores.manage | Set the profile of a store that has no owner. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/profile-revisions/{revisionId}/approve` | Staff: stores.manage | Approve a waiting profile edit with all translations. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/profile-revisions/{revisionId}/reject` | Staff: stores.manage | Reject a waiting profile edit. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/media/{mediaId}/approve` | Staff: stores.manage | Approve a waiting store photo. | 204, 401, 403, 404, 409 |
| POST | `/api/admin/stores/{id}/media/{mediaId}/reject` | Staff: stores.manage | Reject a waiting store photo. | 204, 400, 401, 403, 404, 409 |
| GET | `/api/merchant/store` | Merchant | Get my store. | 200, 401, 403, 404 |
| PUT | `/api/merchant/store/profile` | Merchant | Propose a new store name/description. | 202, 400, 401, 403, 404, 409 |
| PUT | `/api/merchant/store/location` | Merchant | Set my store location. | 204, 400, 401, 403, 404 |
| POST | `/api/merchant/store/media` | Merchant | Add a photo to my store. | 201, 400, 401, 403, 404 |
| PUT | `/api/merchant/store/media/{mediaId}` | Merchant | Change one of my store photos. | 204, 400, 401, 403, 404 |
| DELETE | `/api/merchant/store/media/{mediaId}` | Merchant | Remove one of my store photos. | 204, 401, 403, 404 |
| GET | `/api/admin/store-categories` | Staff: stores.manage | List store categories (team). | 200, 401, 403 |
| POST | `/api/admin/store-categories` | Staff: stores.manage | Create a store category. | 201, 400, 401, 403, 409 |
| PUT | `/api/admin/store-categories/{id}` | Staff: stores.manage | Update a store category. | 204, 400, 401, 403, 404 |
| GET | `/api/store-categories` | Anonymous | List store categories. | 200 |
| GET | `/api/stores` | Anonymous | Browse active stores. | 200 |
| GET | `/api/stores/{id}` | Anonymous | Get a public store page. | 200, 404 |

### المنتجات والمخزون والعروض (Listings) — 38

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/admin/products/pending` | Staff: catalog.manage | List products waiting for review. | 200, 401, 403 |
| GET | `/api/admin/products` | Staff: catalog.manage | List every product for the team (any state). | 200, 400, 401, 403 |
| GET | `/api/admin/products/{id}` | Staff: catalog.manage | Get one product for review. | 200, 401, 403, 404 |
| POST | `/api/admin/products/{id}/approve` | Staff: catalog.manage | Approve a product with all translations. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/products/{id}/reject` | Staff: catalog.manage | Reject a waiting product. | 204, 400, 401, 403, 404, 409 |
| GET | `/api/admin/offers/pending` | Staff: catalog.manage | List offers waiting for review. | 200, 401, 403 |
| GET | `/api/admin/offers` | Staff: catalog.manage | List every offer for the team (any state). | 200, 400, 401, 403 |
| POST | `/api/admin/offers/{id}/approve` | Staff: catalog.manage | Approve a discount offer. | 204, 401, 403, 404, 409 |
| POST | `/api/admin/offers/{id}/reject` | Staff: catalog.manage | Reject a discount offer. | 204, 400, 401, 403, 404, 409 |
| GET | `/api/admin/product-categories` | Staff: catalog.manage | Get the product category tree (team). | 200, 401, 403 |
| POST | `/api/admin/product-categories` | Staff: catalog.manage | Create a product category. | 201, 400, 401, 403, 404, 409 |
| PUT | `/api/admin/product-categories/{id}` | Staff: catalog.manage | Rename or turn a product category on/off. | 204, 400, 401, 403, 404 |
| POST | `/api/admin/stores/{storeId}/inventory-sync` | Staff: stock.manage | Pull a store's stock from its inventory source. | 200, 400, 401, 403, 404 |
| GET | `/api/products` | Anonymous | Browse the public product catalog. | 200 |
| GET | `/api/products/{id}` | Anonymous | Get a public product page. | 200, 404 |
| GET | `/api/product-categories` | Anonymous | List active product categories. | 200 |
| GET | `/api/offers` | Anonymous | List running discount offers. | 200 |
| POST | `/api/merchant/products` | Merchant | Create a product (Pending). | 201, 400, 401, 403, 404 |
| GET | `/api/merchant/products` | Merchant | List my products. | 200, 401, 403, 404 |
| GET | `/api/merchant/products/{id}` | Merchant | Get one of my products. | 200, 401, 403, 404 |
| PUT | `/api/merchant/products/{id}` | Merchant | Update my product's texts, category, price and codes. | 204, 400, 401, 403, 404 |
| POST | `/api/merchant/products/{id}/variants` | Merchant | Add a color/size variant. | 201, 400, 401, 403, 404, 409 |
| PUT | `/api/merchant/products/{id}/variants/{variantId}` | Merchant | Change a variant's color, size or SKU. | 204, 400, 401, 403, 404, 409 |
| DELETE | `/api/merchant/products/{id}/variants/{variantId}` | Merchant | Remove a variant. | 204, 401, 403, 404, 409 |
| POST | `/api/merchant/products/{id}/extras` | Merchant | Add a paid extra (gift wrap, engraving…). | 201, 400, 401, 403, 404 |
| PUT | `/api/merchant/products/{id}/extras/{extraId}` | Merchant | Change an extra or switch its availability. | 204, 400, 401, 403, 404 |
| DELETE | `/api/merchant/products/{id}/extras/{extraId}` | Merchant | Remove an extra. | 204, 401, 403, 404 |
| POST | `/api/merchant/products/{id}/media` | Merchant | Add a photo to my product. | 204, 400, 401, 403, 404 |
| DELETE | `/api/merchant/products/{id}/media` | Merchant | Remove a photo from my product. | 204, 401, 403, 404 |
| POST | `/api/merchant/products/{id}/archive` | Merchant | Archive (delete) my product. | 204, 401, 403, 404, 409 |
| POST | `/api/merchant/products/{id}/unarchive` | Merchant | Bring my product back from the archive. | 204, 401, 403, 404, 409 |
| GET | `/api/merchant/products/{id}/stock-movements` | Merchant | Read my product's stock log. | 200, 401, 403, 404 |
| PUT | `/api/merchant/stock` | Merchant | Change stock quantities. | 200, 400, 401, 403, 404 |
| POST | `/api/merchant/stock/import` | Merchant | Import stock from a CSV file. | 200, 400, 401, 403 |
| GET | `/api/merchant/offers` | Merchant | List my discount offers. | 200, 401, 403, 404 |
| POST | `/api/merchant/offers` | Merchant | Create a discount offer on my product. | 201, 400, 401, 403, 404, 409 |
| PUT | `/api/merchant/offers/{id}` | Merchant | Change my offer's terms. | 204, 400, 401, 403, 404, 409 |
| DELETE | `/api/merchant/offers/{id}` | Merchant | Cancel my offer. | 204, 401, 403, 404, 409 |

### الأنشطة والكورسات والخدمات والحجوزات (Bookables) — 29

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/admin/bookables/pending` | Staff: catalog.manage | List activities, courses and services waiting for review. | 200, 400, 401, 403 |
| GET | `/api/admin/bookables` | Staff: catalog.manage | List every activity, course and service for the team. | 200, 400, 401, 403 |
| GET | `/api/admin/bookables/{id}` | Staff: catalog.manage | Get one bookable for review. | 200, 401, 403, 404 |
| POST | `/api/admin/bookables/{id}/approve` | Staff: catalog.manage | Approve a bookable with all translations. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/admin/bookables/{id}/reject` | Staff: catalog.manage | Reject a waiting bookable. | 204, 400, 401, 403, 404, 409 |
| GET | `/api/admin/bookable-categories` | Staff: catalog.manage | Get the category tree of one kind (team). | 200, 400, 401, 403 |
| POST | `/api/admin/bookable-categories` | Staff: catalog.manage | Create a bookable category. | 201, 400, 401, 403, 404, 409 |
| PUT | `/api/admin/bookable-categories/{id}` | Staff: catalog.manage | Rename or turn a bookable category on/off. | 204, 400, 401, 403, 404 |
| GET | `/api/admin/bookings` | Staff: orders.manage | Search booking requests (team). | 200, 400, 401, 403 |
| GET | `/api/admin/bookings/{id}` | Staff: orders.manage | Get one booking request (team). | 200, 401, 403, 404 |
| POST | `/api/admin/bookings/{id}/status` | Staff: orders.manage | Move a booking request to its next status. | 204, 400, 401, 403, 404, 409 |
| GET | `/api/{kind}` | Anonymous | Browse public activities, courses or services. | 200, 400 |
| GET | `/api/{kind}/{id}` | Anonymous | Get a public activity, course or service page. | 200, 404 |
| GET | `/api/{kind}/categories` | Anonymous | List active categories of one kind. | 200 |
| POST | `/api/bookings` | Individual + Verified | Request a booking. | 200, 400, 401, 403, 404, 409 |
| GET | `/api/bookings` | Individual | List my booking requests. | 200, 401, 403 |
| GET | `/api/bookings/{id}` | Individual | Get one of my booking requests. | 200, 401, 403, 404 |
| POST | `/api/bookings/{id}/cancel` | Individual | Cancel my booking request. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/merchant/{kind}` | Merchant | Create an activity, course or service (Pending). | 201, 400, 401, 403, 404 |
| GET | `/api/merchant/{kind}` | Merchant | List my activities, courses or services. | 200, 400, 401, 403, 404 |
| GET | `/api/merchant/{kind}/{id}` | Merchant | Get one of my bookables. | 200, 401, 403, 404 |
| PUT | `/api/merchant/{kind}/{id}` | Merchant | Update my bookable's content, price and place. | 204, 400, 401, 403, 404, 409 |
| PUT | `/api/merchant/{kind}/{id}/details` | Merchant | Replace my bookable's kind-specific details. | 204, 400, 401, 403, 404, 409 |
| POST | `/api/merchant/{kind}/{id}/media` | Merchant | Add a photo to my bookable. | 204, 400, 401, 403, 404, 409 |
| DELETE | `/api/merchant/{kind}/{id}/media` | Merchant | Remove a photo from my bookable. | 204, 401, 403, 404, 409 |
| POST | `/api/merchant/{kind}/{id}/archive` | Merchant | Archive my bookable. | 204, 401, 403, 404, 409 |
| POST | `/api/merchant/{kind}/{id}/unarchive` | Merchant | Bring my bookable back from the archive. | 204, 401, 403, 404, 409 |
| GET | `/api/merchant/bookings` | Merchant | List booking requests for my store. | 200, 400, 401, 403, 404 |
| GET | `/api/merchant/bookings/{id}` | Merchant | Get one booking request for my store. | 200, 401, 403, 404 |

### السلة والشراء والطلبات (Commerce) — 12

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/cart` | Individual | Get my cart. | 200, 401, 403 |
| POST | `/api/cart/lines` | Individual | Add a product to my cart. | 201, 400, 401, 403, 404, 409 |
| PUT | `/api/cart/lines/{lineId}` | Individual | Change a cart line's quantity. | 204, 400, 401, 403, 404, 409 |
| DELETE | `/api/cart/lines/{lineId}` | Individual | Remove a cart line. | 204, 401, 403, 404 |
| POST | `/api/checkout` | Individual + Verified | Turn my cart into purchase requests. | 200, 400, 401, 403, 409 |
| GET | `/api/orders` | Individual | List my purchase requests. | 200, 401, 403 |
| GET | `/api/orders/{id}` | Individual | Get one of my purchase requests. | 200, 401, 403, 404 |
| GET | `/api/merchant/orders` | Merchant | List purchase requests for my store. | 200, 400, 401, 403, 404 |
| GET | `/api/merchant/orders/{id}` | Merchant | Get one purchase request for my store. | 200, 401, 403, 404 |
| GET | `/api/admin/order-requests` | Staff: orders.manage | Search purchase requests (team). | 200, 400, 401, 403 |
| GET | `/api/admin/order-requests/{id}` | Staff: orders.manage | Get one purchase request (team). | 200, 401, 403, 404 |
| POST | `/api/admin/order-requests/{id}/status` | Staff: orders.manage | Move a purchase request to its next status. | 204, 400, 401, 403, 404, 409 |

### التقييمات (Reviews) — 6

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/{target}/{targetId}/reviews` | Anonymous | List reviews of a store, product, activity, course or service. | 200, 400 |
| PUT | `/api/{target}/{targetId}/reviews/mine` | Individual | Write or edit my review. | 200, 400, 401, 403, 404, 409 |
| DELETE | `/api/{target}/{targetId}/reviews/mine` | Individual | Withdraw my review. | 204, 401, 403, 404, 409 |
| GET | `/api/merchant/store/reviews` | Merchant | List reviews on my store and its listings. | 200, 401, 403, 404 |
| DELETE | `/api/admin/reviews/{id}` | Staff: moderation | Remove a review (moderation). | 204, 400, 401, 403, 404, 409 |
| GET | `/api/admin/reviews` | Staff: moderation | List reviews for moderation (by store, target, removed, comment). | 200, 400, 401, 403 |

### الإشعارات (NotificationCenter) — 4

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/notifications` | Signed in | List my in-app notifications. | 200, 401 |
| GET | `/api/notifications/unread-count` | Signed in | Count my unread notifications. | 200, 401 |
| POST | `/api/notifications/{id}/read` | Signed in | Mark one notification as read. | 204, 401, 404 |
| POST | `/api/notifications/read-all` | Signed in | Mark all my notifications as read. | 204, 401 |

### رفع الملفات (Storage) — 4

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| POST | `/api/files` | Merchant | Upload one image file. | 201, 400, 401, 403, 429 |
| GET | `/api/files/mine` | Merchant | List my uploaded files. | 200, 401, 403 |
| DELETE | `/api/files/{id}` | Merchant | Delete one of my uploads. | 204, 401, 403, 404, 409 |
| GET | `/api/files/content/{**key}` | Anonymous | Read a stored file through a signed link. | 200, 404 |

### إعدادات المنصة ولوحات الملخص (Platform admin) — 6

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/api/admin/settings` | Staff: settings.manage | Get the runtime platform settings. | 200, 401, 403 |
| PUT | `/api/admin/settings` | Staff: settings.manage | Change runtime platform settings. | 200, 400, 401, 403 |
| GET | `/api/admin/dashboard/summary` | Staff | Team dashboard summary, by the caller's permissions. | 200, 401, 403 |
| GET | `/api/admin/dashboard/products-by-store` | Staff: catalog.manage | Product counts by store and state. | 200, 401, 403 |
| GET | `/api/admin/audit` | Staff: audit.read | Read the audit trail (safe fields, secrets masked). | 200, 400, 401, 403 |
| GET | `/api/merchant/dashboard/summary` | Merchant | Merchant dashboard summary for my store. | 200, 401, 403 |

### المنصة: الصحة وSwagger والتشخيص (Platform) — 11

| Method | Path | Role / Permission | Description | Statuses |
| --- | --- | --- | --- | --- |
| GET | `/` | Anonymous | API status. | 200 |
| GET | `/health/live` | Anonymous | Liveness probe. | 200 |
| GET | `/health/ready` | Anonymous | Readiness probe (database and ready checks). | 200, 503 |
| GET | `/health` | Anonymous | All health checks. | 200, 503 |
| GET | `/openapi/v1.json` | Anonymous (Development only) | Development: OpenAPI document. | 200 |
| GET | `/swagger` | Anonymous (Development only) | Development: Swagger UI. | 200 |
| GET | `/_diag/errors/exception` | Anonymous + Development only | Development: throw an unhandled exception. | 500 |
| GET | `/_diag/errors/business` | Anonymous + Development only | Development: return a business rule failure. | 400 |
| POST | `/_diag/prices` | Anonymous + Development only | Development: validate a sample price request. | 200, 400 |
| GET | `/_diag/messages` | Anonymous + Development only | Development: read the messages the development senders produced. | 200 |
| GET | `/_diag/limited` | Anonymous + Development only | Development: hit the strict rate limit. | 200, 429 |

> `{kind}` = `activities` أو `courses` أو `services`. `{target}` = `stores` أو `products` أو `activities` أو `courses` أو `services`.

## 2) الـ Flows خطوة بخطوة

### أ) تسجيل تاجر ← ربطه بمتجر ← موافقة الفريق

1. التاجر: `POST /api/identity/register/merchant` (إيميل أو تليفون على الأقل؛ Rate limit خاص بالتسجيل: 5 كل 15 دقيقة) ← 201 بالـ userId.
2. التاجر يسجّل دخول `POST /api/identity/auth/login` ثم `POST /api/identity/verification/email/send` ثم `POST /api/identity/verification/email/confirm` بالكود (OTP 6 أرقام، صالح 10 دقايق). بعدها `POST /api/identity/auth/refresh` عشان الـ token يبقى فيه verified.
3. الفريق (`stores.manage`): `POST /api/admin/stores` ← متجر **Draft** برقم `SS-…`، فئة، عملة، وأول ملف (اسم/وصف بلغة واحدة) **مستني موافقة**. القدرات بتيجي من افتراضي الفئة.
4. الفريق: `POST /api/admin/stores/{id}/owner` بـ `userId` التاجر. الشروط: حساب Merchant، نشط، إيميله مأكد لو عنده إيميل، ومالوش متجر تاني (متجر واحد لكل تاجر). المتجر Closed أو له مالك ← 409.
   - الـ userId بيتجاب من `GET /api/admin/merchants?unlinked=true&search=…` (`stores.manage`): التجار اللي لسه مالهمش متجر، و `canBeLinked` بتقول لو الحساب هيعدّي شروط الربط.
5. التاجر: `GET /api/merchant/store` (404 قبل الربط) ← يعدّل الملف `PUT /api/merchant/store/profile` (202، اقتراح واحد مستني في المرة) ويرفع صور: `POST /api/files` (purpose `store-media`) ثم `POST /api/merchant/store/media` (logo/cover/gallery).
6. الفريق: `GET /api/admin/stores/review-queue` ← `POST …/profile-revisions/{revisionId}/approve` بالترجمات لكل اللغات (ar, en, ru) أو `reject` بسبب، و `POST …/media/{mediaId}/approve|reject`.
7. الفريق: `POST /api/admin/stores/{id}/activate` ← محتاج ملف معتمد + مالك (409 غير كده). من هنا المتجر بيظهر في `GET /api/stores` وبيقدر ينشر حسب قدراته (`PUT …/capabilities`).
8. إيقاف/رجوع: `suspend` · `restore` · `close` (نهائي)، أو `suspend-with-owner` · `restore-with-owner` (المتجر والحساب مع بعض، والجلسات بتتقفل).
   - من شاشة المستخدمين: `POST /api/admin/users/{id}/suspend` لتاجر متجره Active بيمشي على **نفس** handler بتاع `suspend-with-owner` (مش منطق مكرر).
- إشعار داخل التطبيق لمالك المتجر عند موافقة/رفض الملف (`STR.Profile.Approved` / `STR.Profile.Rejected` بالسبب) والصور (`STR.Media.Approved` / `STR.Media.Rejected`)، وعند ربط المتجر بحسابه (`STR.Store.OwnerLinked`، للربط ونقل الملكية للمالك الجديد)، وعند إيقاف المتجر (`STR.Store.Suspended` بالسبب) أو رجوعه (`STR.Store.Restored`)، سواء من `suspend`/`restore` أو `suspend-with-owner`/`restore-with-owner` أو إيقاف التاجر من شاشة المستخدمين. المتجر اللي مالوش مالك مابيتبعتلوش حاجة.

### ب) رفع صورة ← نشر منتج

1. التاجر (متجره فيه قدرة Products، غير كده 403): `POST /api/merchant/products` ← منتج **Pending** بنصوص بلغة واحدة، سعر بعملة المتجر، SKU/باركود اختياري، ومخزون مبدئي (بيتسجل في سجل المخزون).
2. `POST /api/files` (multipart، صورة، حد أقصى 10 MB حسب `Storage:MaxUploadBytes`، purpose `product-media`) ← `key`.
3. `POST /api/merchant/products/{id}/media` بالـ key (حد أقصى 20 صورة؛ 360° محتاجة فلاج المتجر). اختياري: variants (لون/مقاس) و extras.
4. أي تعديل يشوفه العميل (نص، فئة، سعر، صور، variants، extras) بيرجّع المنتج **Pending**. المخزون لأ.
5. الفريق (`catalog.manage`): `GET /api/admin/products/pending` ← `GET /api/admin/products/{id}` ← `POST …/approve` بالـ version + الترجمات لكل اللغات (409 لو التاجر عدّل في النص)، أو `reject` بسبب.
6. المنتج بيظهر في `GET /api/products` و `GET /api/products/{id}` طالما المتجر Active وفيه Products.
7. العروض: `POST /api/merchant/offers` (نسبة 1–99 أو مبلغ ثابت، فترة مش متداخلة) ← موافقة منفصلة `POST /api/admin/offers/{id}/approve`؛ لحد الموافقة المنتج بيتباع بالسعر الكامل.
- إشعار داخل التطبيق لمالك المتجر: `LST.Product.Approved` / `LST.Product.Rejected` بالسبب، و `LST.Offer.Approved` / `LST.Offer.Rejected` باسم المنتج.

### ج) حجز نشاط (Activity)

1. التاجر (قدرة Activities): `POST /api/merchant/activities` بالتفاصيل (`details` JSON: المواعيد والسعة…) ← Pending، صور زي المنتجات، والفريق يوافق `POST /api/admin/bookables/{id}/approve`.
2. العميل: `GET /api/activities` ← `GET /api/activities/{id}`.
3. العميل (Individual + Verified): `POST /api/bookings` مع header `Idempotency-Key` و `{bookableId, date, time "HH:mm" من مواعيد النشاط, people, options ("pickup")}`.
4. النتيجة: طلب حجز **Requested** بتقدير سعر، إشعار لمالك المتجر `BKB.Booking.Requested`، ولينك WhatsApp للفريق. مفيش دفع.
5. الفريق (`orders.manage`): `POST /api/admin/bookings/{id}/status` للأمام بس: Requested → Contacted → Confirmed → Completed، والعميل بيتبعتله `BKB.Booking.StatusChanged`.
6. العميل يقدر يلغي `POST /api/bookings/{id}/cancel` بسبب طالما Requested أو Contacted. اللي يفضل Requested أكتر من 48 ساعة (إعداد `Bookables:RequestedExpiryHours`) بيتلغي أوتوماتيك.
7. التاجر: قراءة بس `GET /api/merchant/bookings`.

### د) Checkout وحالات الطلب

1. العميل (Individual): `POST /api/cart/lines` (منتجات فيزيكال بس، كمية 1–99، حد أقصى 50 سطر) ← `GET /api/cart` (أسعار النهارده + علامات "السعر اتغير/غير متاح").
2. العميل (Individual + Verified): `POST /api/checkout` مع `Idempotency-Key` (ونفس المفتاح بيرجّع نفس الطلبات)، واختياري `{lineIds}`.
   - لو سعر اتغير ← السلة بتتحدّث والرد 409 عشان العميل يراجع.
   - غير كده: **طلب لكل متجر** بحالة Requested، المخزون بيتخصم (كله أو لا شيء)، السطور بتتشال من السلة، والرد فيه الأرقام + لينك WhatsApp للفريق. مفيش دفع أونلاين.
3. الفريق (`orders.manage`): `POST /api/admin/order-requests/{id}/status` — للأمام بس: **Requested → Contacted → Paid → Shipped → Delivered** (ينفع يتخطى خطوة، عمره ما يرجع)، ملاحظة لحد 1000 حرف في السجل.
   - **OnHold**: لما العميل يتوقف (أو المتجر يتوقف مع مالكه) الطلبات Requested/Contacted/Paid بتتعلق، والمخزون يفضل محجوز، والـ 48 ساعة مابتحسبش؛ ولما الحساب يرجع كل طلب يرجع لحالته، والـ 48 ساعة تبدأ من الرجوع. التفاصيل في `docs/build/21-user-hold.md`.
4. **Cancelled**: من الفريق بس، قبل Shipped، بسبب، والمخزون بيرجع. Job كل 15 دقيقة بيلغي اللي فضل Requested أكتر من 48 ساعة (`Commerce:RequestedExpiryHours`) ويرجّع المخزون.
5. العميل: `GET /api/orders`، `GET /api/orders/{id}`. التاجر: `GET /api/merchant/orders` قراءة بس (Q7).
- إشعارات داخل التطبيق زي الحجوزات: `COM.Order.Requested` لمالك كل متجر بعد الـ checkout، و `COM.Order.StatusChanged` للعميل مع كل تغيير حالة من الفريق ومع الإلغاء الأوتوماتيك.

## 3) الفجوات لكل موديول (مقارنة بخطة نواة التجارة + المتفق عليه)

| الموديول | الفجوة | الحالة |
| --- | --- | --- |
| Identity | ~~إدارة المستخدمين~~: `GET /api/admin/users` (نوع، حالة، بحث، pagination)، `GET users/{id}`، `suspend` · `restore` · `close` بصلاحية `users.manage`، وكله في الـ audit | **اتقفل** (feature/user-management) |
| Identity | ~~تعديل البروفايل للعميل~~: `PUT /api/identity/me/profile` (الاسم، اللغة، المدينة) و `GET /api/identity/me` بيرجّع البروفايل | **اتقفل** (feature/profile-settings) |
| Identity | تغيير الإيميل/التليفون، وتأكيد التليفون (الكود بيقول "Phone verification is postponed") | ناقص / مؤجل |
| Identity | حذف الحساب بطلب المستخدم | ناقص (غير مؤكد إذا كان متفق عليه) |
| Identity | إدارة الفريق: مفيش إيقاف/حذف staff، بس إنشاء وتعديل صلاحيات وقائمة | ناقص جزئي |
| Platform | ~~إعدادات المنصة~~: `GET/PUT /api/admin/settings` بصلاحية `settings.manage` (واتساب، قوالب الطلب والحجز، اللغات) | **اتقفل** (feature/profile-settings) |
| Platform | ~~`GET dashboard/summary`~~: `GET /api/admin/dashboard/summary` (حسب الصلاحيات) و `GET /api/merchant/dashboard/summary` | **اتقفل** (feature/profile-settings) |
| Stores | ~~`GET merchants?unlinked=true`~~ للربط: `GET /api/admin/merchants?unlinked=true&search=` بصلاحية `stores.manage` | **اتقفل** (feature/user-management) |
| Identity | ~~إغلاق حساب عميل عنده طلبات مفتوحة~~: بيترفض 409 بالعدد، وإيقاف المستخدم بيعلّق طلباته وحجوزاته (OnHold) لحد ما يرجع | **اتقفل** (feature/user-hold) |
| Identity | الاسترجاع (restore) مع المتجر — **اقتراح P2 تحت** | محتاج قرار (فيه اقتراح) |
| Identity / Stores | في suspend-with-owner حساب المالك (Identity) لسه في transaction لوحده بالتعويض (بقى idempotent والفشل بيتسجل — D64/D65)، والمتجر وطلباته في transaction واحدة | قرار Karim: Identity مايدخلش دلوقتي |
| Commerce / Bookables | طلب اتعلق لسببين: **اتحل** (D61–D63) — بيرجع لما العميل والمتجر الاتنين يرجعوا | اتقرر |
| Stores / Commerce / Bookables | ~~`restore` العادي للمتجر مابيرجّعش طلباته المعلّقة~~: **اتقرر واتنفذ** (قرار Karim 2026-12-08، D67–D68) — `restore` العادي بيرجّعها بنفس قاعدة `restore-with-owner` | اتقرر |
| Commerce / Bookables | `CommerceDbContext` و `BookablesDbContext` بقوا بينضموا للـ transaction المشتركة: محتاجة اختبارات الداتابيز تشتغل قبل الدمج زي S2 | محتاج تشغيل |
| Identity | حذف/إخفاء بيانات الحساب المقفول (GDPR-style) | محتاج قرار |
| Identity | إدارة عناوين العميل (`individual_addresses` موجودة في الدومين) و تاريخ الميلاد: برا الـ PUT profile | محتاج قرار |
| Platform | إضافة لغة جديدة غير ar/en/ru: محتاجة نصوص في كتالوج الأخطاء والإشعارات الأول | محتاج قرار |
| Platform | Migration الـ schema الجديد `platform`: بتتولد بـ `scripts/docker-migrations.ps1` (أو verify-local)؛ لحد ما تتعمل، الإعدادات بتشتغل من appsettings | محتاج تشغيل |
| Stores | `GET stores/{id}/status-log` كـ endpoint منفصل (السجل ممكن يكون جوه `GET admin/stores/{id}` — غير مؤكد) | غير مؤكد |
| Stores | التاجر مايقدرش يطلب فتح متجر؛ الفريق بس بينشئ | محتاج قرار |
| Stores / Listings | ~~رد الفريق على الطلبات~~: إشعار داخل التطبيق للتاجر بموافقة/رفض المتجر والصور والمنتج والعرض | **اتقفل** (feature/notifications-users) |
| Listings | فلترة عامة بـ `?currency=` للتقدير (في الخطة Q6) مش موجودة في الكود | ناقص |
| Listings | `If-Match` للـ version: الكود بياخد الـ version في الـ body بدل الـ header | اختلاف عن الخطة (محتاج قرار) |
| Commerce | ~~إشعارات الطلبات~~: طلب جديد للتاجر + تغيير الحالة للعميل | **اتقفل** (feature/notifications-users) |
| Commerce | الملاحظة اللي الفريق بيكتبها مع الحالة مش بتوصل في الإشعار (بتفضل في السجل) — رد مكتوب من الفريق للعميل | محتاج قرار |
| Notifications | الإشعارات الجديدة داخل التطبيق بس؛ الحجوزات InApp + Email. هل نضيف Email (سطر في الـ json)؟ | محتاج قرار |
| Commerce | التاجر يغيّر حالة الطلب | قراءة بس (Q7 قرار v1) |
| Commerce | العميل يلغي طلب شراء | مش موجود (Q8: الإلغاء من الفريق بس) |
| Bookables | قدرات Trips / Hotels / Restaurants متعرّفة في فلاجات المتجر ومالهاش endpoints | محتاج قرار |
| Reviews | `GET admin/reviews?storeId=` للفريق (فيه حذف بس) | ناقص |
| Reviews | التقييم مش مربوط بشراء/حجز (Q10: مش لازم في v1) | قرار v1 |
| Notifications | إشعارات Push وقنوات WhatsApp/SMS حقيقية (مفيش sender غير الـ Development log) | ناقص |
| Storage | مزوّد تخزين سحابي (الموجود `local` بس) | ناقص |

## 4) الجاهزية للإنتاج

| البند | الوضع في الكود | الحالة | الأولوية |
| --- | --- | --- | --- |
| الإعدادات والأسرار | appsettings بقيم فاضية لـ `Jwt:SigningKeys`، `Otp:Pepper`، `Storage:SigningKey`، SMTP؛ فيه `ValidateOnStart` للـ Platform، والـ Pepper لازم ≥ 32 byte، والـ JWT keys بتتشيك. مكان الأسرار في الإنتاج (Key Vault/Secrets) غير مؤكد | محتاج قرار | P0 |
| CORS | `AddCors` + `Platform:Cors:AllowedOrigins` (فاضية افتراضيًا) | محتاج قرار (دومينات الويب/لوحة التحكم) | P0 |
| HTTPS | `UseHsts` + `UseHttpsRedirection` خارج Development، و `ForwardedHeaders` معمولة؛ الكونتينر بيسمع HTTP على 8080 ← TLS عند reverse proxy (غير مؤكد أي proxy) | موجود (ناقص قرار الـ proxy) | P0 |
| Logging / Monitoring | Serilog (console + Seq) و OpenTelemetry (OTLP traces/metrics)، TraceId في كل سطر، request logging، health checks؛ الـ URLs فاضية | موجود، محتاج قرار مكان الـ Seq/OTLP والتنبيهات | P1 |
| نسخ احتياطي للداتابيز | مفيش أي backup/pg_dump في compose أو السكربتات | ناقص | P0 |
| تخزين الصور سحابي | `LocalObjectStorage` بس (volume `/data/storage`)؛ الـ abstraction `IObjectStorage` + provider registry جاهزين | ناقص | P0 |
| مزوّد Email | `SmtpEmailSender` موجود، محتاج بيانات SMTP حقيقية | موجود، محتاج قرار المزوّد | P1 |
| مزوّد SMS / WhatsApp | `ISmsSender` و `IWhatsAppSender` interfaces؛ التنفيذ الوحيد Development log. رسالة الطلب حاليًا لينك wa.me يفتحه العميل | ناقص | P1 |
| Rate limits | Global 100/دقيقة، Strict 5/دقيقة (login وغيره)، Registration 5/15 دقيقة، Uploads؛ قفل الحساب بعد محاولات دخول فاشلة | موجود | — |
| CI و dotnet format | `.github/workflows/ci.yml`: build (warnings = errors) + tests (Testcontainers) + `dotnet format --verify-no-changes` + فحص الحزم المصابة + no pending model changes | موجود | — |
| Docker image للإنتاج | `docker/api/Dockerfile` multi-stage (sdk ← aspnet) على 8080؛ مفيش `USER` غير root، ومفيش compose/manifest للإنتاج، ومفيش تطبيق migrations أوتوماتيك (بتتعمل بـ tools) | ناقص جزئي | P1 |
| Pagination / بحث | `PageRequest` افتراضي 20 وأقصى 100 على كل القوايم؛ بحث نصي وفلاتر (فئة، متجر، سعر، حالة، تاريخ)؛ مفيش full-text search | موجود (بحث متقدم ناقص) | P2 |
| الأمان | JWT + refresh rotation + جلسات (حد 10)، صلاحيات للفريق، security headers (nosniff، X-Frame DENY، Referrer، CSP)، Idempotency-Key للشراء والحجز، ProblemDetails من غير تفاصيل داخلية، Swagger و `_diag` في Development بس | موجود | — |
| الأمان (ناقص) | مراجعة pentest، سياسة CORS نهائية، تدوير مفاتيح JWT في الإنتاج (KeyRing يدعم أكتر من مفتاح) — غير مؤكد التشغيل | محتاج قرار | P1 |

## 4.1) قرارات صغيرة اتاخدت في إدارة المستخدمين (feature/user-management)

| # | القرار | السبب |
| --- | --- | --- |
| D1 | `/api/admin/users` للأفراد والتجار بس؛ حسابات الفريق بتفضل في `/api/admin/staff` (`staff.manage`)، و `GET users/{id}` لحساب staff بيرجّع 404، و `type=staff` بيرجّع 400 | صلاحيتين منفصلتين، ومحدش بـ `users.manage` يوقف زميل في الفريق |
| D2 | إيقاف تاجر متجره **Active** بيروح لـ `SuspendStoreAndOwnerCommand` (نفس handler الـ suspend-with-owner) عن طريق port في `Identity.Contracts` اسمه `IOwnedStoreActions` و Stores هو اللي بينفّذه | المنطق في مكان واحد، و Identity مايعتمدش على Stores |
| D3 | تاجر متجره Draft أو Suspended أو Closed أو مالوش متجر ← الحساب بيتوقف لوحده | مفيش متجر live محتاج مسؤول |
| D4 | `restore` بيرجّع الحساب بس؛ المتجر بيترجع من شاشة المتجر (`restore` أو `restore-with-owner`) | رجوع المتجر ليه شروط go-live خاصة بيه |
| D5 | `close` محتاج سبب (لحد 1000 حرف) بيتسجل في الـ audit بس (مفيش عمود له)، ونهائي، وبيقفل كل الجلسات | الإغلاق نهائي في الـ Domain أصلًا |
| D6 | تاجر لسه مالك لمتجر مش Closed ← `close` بيرجّع 409 `ID.User.OwnsStore` | متجر عمره ما يفضل من غير مالك موجود |
| D7 | الـ audit: تغيير حالة الـ User بيتسجل أوتوماتيك (الكيان `[Audited]`)، وفوقه أحداث صريحة `identity.user.suspended` · `restored` · `closed` بالسبب ورقم المتجر | "مين عمل إيه وليه" في سطر واحد |
| D8 | الإيقاف بقى كمان بيمسح كاش الجلسات (`ISessionValidator.Forget`) جوه `AccountSuspension` المشترك، فالـ access token القديم بيترفض على نفس السيرفر فورًا (وعلى سيرفرات تانية خلال 30 ثانية) | "إيقاف المستخدم بيقفل كل جلساته" فعلًا، وده بيفيد suspend-with-owner كمان |
| D9 | البحث: email أو تليفون أو الاسم، حساس للحروف لأ (`ILIKE`)، وعلامات `%` و `_` بتتعامل كحروف عادية؛ SQL ثابت بـ parameters | الاسم والإيميل في جداول مختلفة (TPT) وورا value converters |
| D10 | `GET /api/admin/merchants` من غير `unlinked` بيرجّع كل التجار ومعاهم المتجر المربوط (id، رقم، حالة)؛ و `canBeLinked` = مالوش متجر + Active + إيميله مأكد لو عنده إيميل | نفس شروط `POST stores/{id}/owner` |

## 4.2) قرارات صغيرة اتاخدت في الإشعارات (feature/notifications-users)

| # | القرار | السبب |
| --- | --- | --- |
| D11 | 10 قوالب جديدة بـ ar/en/ru في `Stores/Listings/Commerce.notifications.json`، والـ keys ثابتة في `StoresNotifications` و `ListingsNotifications` و `CommerceNotifications` زي `IdentityNotifications` | نفس كتالوج الإشعارات، واختبار معماري بيتأكد إن كل key ليه قالب بكل اللغات وبنفس الـ parameters |
| D12 | القناة InApp بس (الطلب كان "داخل التطبيق") | Email يتضاف بكلمة في الـ json لو اتقرر |
| D13 | ~~Best effort بعد الحفظ~~ ← اتغيّر (D20): الإشعار بيتحفظ جوه نفس الـ transaction | — |
| D14 | المستلم: مالك المتجر الحالي (Stores من الـ aggregate، Listings/Commerce من `IStoreDirectory`)؛ متجر من غير مالك ← مفيش إشعار | مفيش حد يستلم |
| D15 | الـ parameters: رقم المتجر للمتجر، اسم المنتج بلغة التاجر للمنتج والعرض، رقم الطلب والحالة (بالإنجليزي زي الحجوزات) للطلبات، والسبب في الرفض | نفس أسلوب `BKB.Booking.*` |
| D16 | الإلغاء الأوتوماتيك لطلب الشراء (بعد 48 ساعة) بيبعت `COM.Order.StatusChanged` كمان | العميل يعرف إن طلبه اتلغى؛ الحجوزات لسه مابتعملش كده (فجوة صغيرة) |
| D17 | الـ checkout بنفس الـ Idempotency-Key تاني مابيبعتش إشعارات تاني | الطلبات نفسها مااتعملتش تاني |
| D18 | الإيقاف مع المالك بيبعت `STR.Store.Suspended` حتى لو الحساب نفسه اتوقف؛ الإشعار بيفضل في التطبيق ويتقري بعد الرجوع | الإشعار بيتسجل ومابيتوهش |
| D19 | نقل الملكية بيبلّغ المالك الجديد بس؛ المالك القديم مابيتبعتلوش (`unlink` كمان من غير إشعار) | مش في الطلب — محتاج قرار لو عايزه |
| D20 | **Transaction مشتركة (S2) للإشعارات**: `NotificationCenterDbContext` بقى `IJoinsAmbientTransaction`؛ لما موديول يفتح `ExecuteInTransactionAsync`، حفظ الإشعار (InApp + سطر الـ Outbox للـ Email) بيتعمل على نفس الـ connection وجوه نفس الـ transaction، فالقرار وإشعاره يتحفظوا مع بعض أو مايتحفظوش. برا أي transaction بيحفظ لوحده زي الأول | قرار Karim (S2) |
| D21 | الاشتراك opt-in: الـ audit trail والموديولات التانية (زي Identity في suspend-with-owner) فاضلين على transaction لوحدهم | سجل الـ audit لازم يفضل حتى لو العملية اترجعت؛ وتغيير كل الموديولات أكبر من الطلب |
| D22 | الـ handlers اللي بتبعت إشعارات بقت تعمل التحميل والتغيير والحفظ والإشعار جوه `ExecuteInTransactionAsync` (المتجر، المنتج، العرض، الطلب، الحجز)، والحاجات اللي بتكلّم موديول تاني بعد الـ commit زي إرجاع المخزون وتحرير الملفات فضلت بعده | الـ retry بيعيد التحميل من الأول |
| D23 | الإشعار مبقاش بيبلع الأخطاء: exception في الإشعار بيرجّع العملية كلها؛ "المستلم مش موجود" بس بيتجاهل | معنى "نفس الـ UoW" |
| D24 | الحجوزات اتحولت لنفس الطريقة (`BKB.Booking.Requested` و `StatusChanged`) | كانت بتبعت بعد الحفظ، مش جوه نفس الـ UoW |
| D25 | إشارة الـ Outbox (`signal.Notify`) لسه بتتبعت قبل الـ commit؛ لو الـ dispatcher صحي بدري مش هيلاقي الرسالة ويلقطها في الـ poll اللي بعده (كل 2 ثانية) | تأخير ثواني بس |
| D26 | Job انتهاء طلبات الشراء: كل طلب في transaction لوحده؛ لو واحدة فشلت الـ batch بيقف ويكمّل في الدورة الجاية | فشل transaction بيمسح الـ tracking |

## 4.3) قرارات صغيرة اتاخدت في البروفايل والإعدادات والملخص (feature/profile-settings)

| # | القرار | السبب |
| --- | --- | --- |
| D27 | `PUT /api/identity/me/profile` للأفراد بس (التاجر والفريق 403)، كامل مش جزئي: الاسم الأول والأخير واللغة إجباريين، والمدينة اختيارية (فاضية = تتمسح) | الطلب حدد الحقول؛ PUT بيستبدل |
| D28 | تاريخ الميلاد والعناوين مش في الـ PUT (تاريخ الميلاد بيفضل زي ما هو) | "العنوان لو موجود في الدومين" = المدينة في `UpdateProfile`؛ العناوين قايمة منفصلة |
| D29 | أخطاء البروفايل من الكتالوج: `ID.Name.Invalid`، `ID.Registration.LanguageUnsupported` (نفس كود التسجيل والفريق)، `ID.Text.InvalidCharacters`، وجديد `ID.Profile.CityInvalid` | إعادة استخدام الموجود |
| D30 | الـ audit: صف الحساب `[Audited]` بيتسجل بالقيمة القديمة والجديدة، وفوقه حدث `identity.profile.updated` فيه أسماء الحقول بس (مش القيم) | البيانات الشخصية متكررش في سطر تاني |
| D31 | اللغة في الـ access token بتتغير مع الـ refresh الجاي، و `GET /me` بيرجعها فورًا | الـ token مابيتعادش إصداره من PUT |
| D32 | الإعدادات في schema لوحده `platform` (جدول `settings`: key + jsonb + updated_at/by)، والـ DbContext في `SharedKernel.Infrastructure/Settings` جنب الـ audit | منصة مش موديول بيزنس؛ نفس نمط الـ audit |
| D33 | الأولوية: قيمة الداتابيز، وبعدها appsettings. `reset` في الـ PUT بيمسح القيمة فترجع لـ appsettings | زي المطلوب |
| D34 | رقم واتساب واحد للفريق بيغطي الطلبات والحجوزات (بيغلب `Commerce:WhatsAppNumber` و `Bookables:WhatsAppNumber`) | الطلب ذكر رقم واحد |
| D35 | اللغات المدعومة = ar/en/ru بس (اللي ليها نصوص في كل الكتالوجات)؛ لازم لغة واحدة على الأقل | "من المدعومة" |
| D36 | القوالب: لغة مدعومة، 1-1000 حرف، لازم `{orders}` (الطلب) أو `{bookings}` (الحجز)، و `{name}` اختياري، ومفيش placeholder تاني | نفس اللي الكود بيبدّله |
| D37 | واتساب بصيغة E.164: `+` وبعدها 8-15 رقم، أول رقم مش صفر، من غير مسافات | "صيغة دولية" |
| D38 | Cache: نسخة في الذاكرة (singleton) بتتحدّث فورًا بعد الـ PUT على نفس السيرفر، وكل دقيقة من الداتابيز على السيرفرات التانية؛ لو الجدول مش موجود بتفضل قيم appsettings | قراية من غير DB في كل request |
| D39 | اللغات المفعلة بقت هي `ISupportedLanguages` للنظام كله (الموافقات، البروفايل، لغة الأخطاء) | تغيير واحد يبان في كل حتة |
| D40 | الأسرار: الجدول مابيقبلش غير 4 keys ثابتة، والـ GET مابيعرضش غيرها، واختبار معماري بيمنع أي key فيه jwt/key/smtp | ممنوع نهائيًا |
| D41 | الـ audit للإعدادات: الصف `[Audited]` بالقديم والجديد، وحدث `platform.settings.updated` فيه old/new لكل key | زي المطلوب |
| D42 | Endpoints الإعدادات والملخص في الـ host (`SouqSharm.Api/Platform`)، لأنه الوحيد اللي بيشوف كل الـ Contracts | "التجميع في Api مش في الدومين" |
| D43 | كل موديول قدّم Contract إحصائيات صغير (`IStoreStatistics`، `IListingStatistics`، `IBookableStatistics`، `IOrderStatistics`، `IReviewStatistics`، `IAccountStatistics`)؛ Commerce و Reviews اتعملهم مشروع Contracts جديد | مفيش مشروع Contracts كان ليهم |
| D44 | ملخص الفريق: كل قسم بيظهر بس لو عنده صلاحيته (stores/catalog/orders/users)، وإلا null؛ أي staff يقدر يطلب الـ endpoint | "حسب صلاحياته" |
| D45 | ملخص التاجر: المتجر دايمًا من الربط بالحساب، ومفيش store id في الـ URL؛ قبل الربط `linked=false` و 200 مش 404 | العزل + شاشة واحدة للتاجر قبل وبعد الربط |
| D46 | "آخر 7 أيام" محسوبة من `IClock` (UTC)، و"الجديد" في الطلبات والحجوزات = Requested | تعريف واحد |
| D47 | الأداء: مفيش جداول جديدة ولا indexes جديدة (index محتاج migration للموديولات). اللي مغطي بـ index: الطلبات والحجوزات (status, created_at)، المنتجات للمتجر (store_id, is_archived)، التقييمات (store_id, created_at). اللي بيعمل scan: عدّ المعلّق للفريق (منتجات/عروض/أنشطة) و `users.created_at` — مقبول بالأحجام الحالية | اقتراح: partial indexes على `approval_state = 'Pending'` و index على `users.created_at` في أول migration جاية |
| D48 | Migration الـ `platform` مش مكتوبة بإيدي: `tools.sh` و CI اتضاف لهم `PlatformSettingsDbContext`، وأول تشغيل لـ `docker-migrations` بيعمل `InitialCreate` | نفس طريقة باقي الـ contexts |
| D49 | `ApiFactory` في الاختبارات بقى يعمل جداول كل الـ schemas (stores، listings، reviews، commerce، bookables، storage، platform) | اختبارات المستخدمين والتجار والملخص محتاجاهم |
## 4.5) قرارات صغيرة اتاخدت في تعليق الطلبات (feature/user-hold)

| # | القرار | السبب |
| --- | --- | --- |
| D50 | حالة `OnHold` جديدة في الطلبات (7) والحجوزات (6)، متخزنة نص في نفس العمود، والحالة السابقة هي `from` بتاع سطر التعليق في سجل الحالات (فيه مين والسبب وإمتى) | مفيش تغيير في الـ schema ولا migration |
| D51 | الحجوزات اللي بتتعلق: Requested و Contacted و **Confirmed** (المقابل لـ Paid في الطلبات)؛ Completed و Cancelled لأ | الطلب ذكر Paid للطلبات بس |
| D52 | طلب OnHold مايتحركش لقدام (409) لحد الرجوع، لكن الفريق يقدر يلغيه (والمخزون يرجع)؛ OnHold مش حالة الفريق يختارها بإيده | عشان "الفريق يلغيها الأول" قبل الإغلاق |
| D53 | الـ 48 ساعة: `RequestedSinceUtc` = آخر مرة الطلب دخل Requested في السجل؛ الطلب اللي رجع بيتحسب من وقت الرجوع، و OnHold عمره ما يبقى stale | زي المطلوب |
| D54 | مهمة الانتهاء لسه بتختار المرشحين بـ `created_at` في الـ SQL، والفحص النهائي في الذاكرة بـ `RequestedSinceUtc`؛ طلبات رجعت قريب ممكن تاخد مكان في الـ batch (100) لحد ما مدتها تخلص | من غير عمود جديد؛ الأثر تأخير دورة مش أكتر |
| D55 | العميل الموقوف: طلباته وحجوزاته هو. التاجر الموقوف **مع متجره** (`suspend-with-owner`، أو من شاشة المستخدمين لتاجر متجره Active): طلبات وحجوزات متجره. إيقاف المتجر لوحده (`suspend`) مابيعلّقش حاجة | زي المطلوب: "لو المتجر موقوف معاه" |
| D56 | رجوع العميل يرجّع طلباته؛ رجوع المتجر مع مالكه يرجّع طلبات المتجر. رجوع حساب التاجر لوحده (من شاشة المستخدمين) مابيرجّعش طلبات المتجر لحد ما المتجر يرجع | المتجر لسه موقوف (اقتراح P2 مستني) |
| D57 | الـ Contract `IOpenRequestHolds` في `Identity.Contracts` (count/hold/release لعميل أو متجر)، و Commerce و Bookables بينفذوه، و Identity و Stores بينادوه | من غير ما موديول يشوف Domain التاني |
| D58 | Transaction: `CommerceDbContext` و `BookablesDbContext` بقوا بينضموا للـ ambient transaction (S2)؛ إيقاف/رجوع العميل = transaction واحدة في Identity، و suspend/restore-with-owner = transaction واحدة في Stores للمتجر والطلبات | "جوه نفس الـ transaction قدر الإمكان" |
| D59 | الإشعارات للعميل: `COM.Order.Held/Resumed` و `BKB.Booking.Held/Resumed` (داخل التطبيق)؛ العميل الموقوف بيشوفها لما يرجع، وعميل المتجر الموقوف بيشوفها على طول | زي المطلوب |
| D60 | الإغلاق: "مفتوح" = أي حالة غير Delivered/Completed و Cancelled، و OnHold و Shipped محسوبين | الإغلاق نهائي؛ Shipped لسه مخلّصش |
| D61 | طلب متعلّق لسببين بيتعلّق **مرة واحدة**: اللي OnHold مابيتعلّقش تاني، فسطر التعليق الأول و `from` بتاعه (الحالة السابقة) بيفضلوا | من غير تغيير schema ومن غير سجل لكل سبب |
| D62 | الفحص عن طريق `IHoldBlocker` جديد في `Identity.Contracts` (جنب `IOpenRequestHolds`): Identity بيجاوب للعملاء (`Suspended`)، و Stores للمتاجر (`Suspended`)؛ `ReleaseAsync` بيسأل blocker الطرف التاني بس | Commerce و Bookables لسه مش شايفين غير `Identity.Contracts` |
| D63 | "موقوف" = الحالة دلوقتي أيًا كان اللي وقّفه، والقراءة من الـ context بتاع نفس الطلب (المتجر اللي رجع Active جوه restore-with-owner محسوب راجع قبل الـ commit) | العميل `Closed` مش محسوب blocker (الإغلاق بيترفض لو فيه طلبات مفتوحة) |
| D64 | الـ undo في suspend/restore-with-owner idempotent: بيقرا الحساب الأول ويرجّعه بس لو لسه في الحالة الجديدة | undo مكرر أو حساب اتغيّر من حد تاني = no-op |
| D65 | الـ undo اللي فشل (error أو exception) مابيترميش: port `IStoresCompensationLog` في Stores.Application، وتنفيذه في Stores.Infrastructure بـ `ILogger` (warning للـ undo، error "ROLLBACK FAILED" بالمتجر والمالك والسبب)، والرد هو الغلط الأصلي | Stores.Application مايعتمدش على Logging؛ الحالة اللي بتفضل آمنة للإعادة |
| D66 | الطلبات المتعلّقة مابتترجعش بـ undo منفصل: هي في transaction المتجر وبترجع معاه؛ ولو اتحفظت برّه، الإعادة مابتعلّقهاش تاني | release منفصل كان هيبعت إشعار "رجع" غلط للعميل |
| D67 | `POST /api/admin/stores/{id}/restore` العادي بيرجّع طلبات وحجوزات المتجر المعلّقة بنفس قاعدة `restore-with-owner` (مش بتاعة عميل لسه موقوف، الحالة السابقة، الـ 48 ساعة من وقت الرجوع، إشعار للعميل)، جوه transaction المتجر وقبل إشعار المالك؛ الكود مشترك (`StoreRequestHolds.ReleaseAsync`) | قرار Karim؛ D61 و D64 بيتطبقوا (الإعادة بتلاقي اللي لسه OnHold بس) |
| D68 | `restore` العادي بقى بيشتغل مرة واحدة من غير retry على الـ conflict (زي باقي العمليات اللي بتعدّي موديولات)؛ الـ conflict بيرجع 409 والإعادة آمنة | قبل كده كان بيعمل retry تلقائي، والـ retry مع تعديلات Commerce/Bookables في الذاكرة مش مضمون |

## 4.6) قرارات قفل v1 (feature/user-hold، `docs/build/22-v1-closeout.md`)

| # | القرار | ليه |
| --- | --- | --- |
| D69 | عنوان المتجر المكتوب (`StoreLocation.Address`) اختياري ومخفي افتراضياً؛ الفريق بينشره أو يخفيه بـ `PUT /api/admin/stores/{id}/address-visibility`؛ الموافقة على الملف مابتنشروش؛ أي عنوان جديد أو متشال بيخفيه تاني (من الفريق أو التاجر)؛ الـ pin على الخريطة فاضل ظاهر | قرار Karim: العناوين القديمة بعد الترقية مخفية لحد ما الفريق ينشرها |
| D70 | عنوان العميل: مكانه الحالي (`IndividualAddress`)، قراءة للفريق بس في `GET /api/admin/users/{id}`، ومفيش API للكتابة في v1 | قرار Karim؛ أي contract للكتابة طلب لوحده |
| D71 | `PUT /api/admin/stores/{id}/profile` للمتجر اللي مالوش مالك بس، وبيمر بسجل المراجعات (submit + approve في خطوة)، ومراجعة واقفة بتتوافق بالنصوص الجديدة | المتجر اللي ليه مالك تعديلاته من المالك |
| D72 | الربط برقم المتجر عن طريق `GET /api/admin/stores?number=` + الـ endpoint الموجود للربط، من غير route جديد | استخدام الموجود |
| D73 | إشعار المالك القديم `STR.Store.OwnerRemoved` بيتحفظ في نفس transaction النقل (outbox)، فمبيوصلش غير لو النقل اتعمل commit | "بعد نقل اتعمل commit" |
| D74 | إنهاء الموظف = إيقاف الحساب الموجود (Suspended بالسبب) + مسح كاش الصلاحيات؛ والرجوع بيحتاج دخول جديد؛ ومينفعش تنهي نفسك. شرط "آخر أدمن" اتشال لأنه مستحيل يحصل (اللي بينفّذ عنده staff.manage) | من غير حالة جديدة ولا schema |
| D75 | `StaffSeeder` idempotent (مبيعملش حاجة لو فيه أي موظف)، الباسورد من البيئة بس، 12 حرف على الأقل، ومبيتسجلش في اللوج؛ بيشتغل بـ `SouqSharm.Api --seed` بعد الـ migrations وكمان عند التشغيل | ترتيب: migrations ثم seed ثم الترافيك |
| D76 | صلاحية جديدة `audit.read` لقراءة الـ audit، منفصلة عن كل صلاحيات الإدارة؛ الـ admin الأول بياخدها (كل الصلاحيات) | "صلاحية منفصلة" |
| D77 | قراءة الـ audit: الحقول الآمنة بس، والتفاصيل بتتخبّى تاني (أسرار `***`، والتواصل متخبي جزئياً)، ومن غير IP ولا user agent ولا trace id | "حقول آمنة" |
| D78 | بحث وصفحات مشتركة: `SearchText` و `ListFilters` (قيمة فلتر مش معروفة = 400 `VAL.Invalid`) و `StableOrder` (الترتيب ثم الـ id)؛ اتطبقت على القوايم الجديدة وقايمة المتاجر بس | من غير إعادة كتابة للريبو |
| D79 | أساس التكاملات في schema الـ platform: inbox (مرة واحدة لكل source + message id، والـ payload بيتخزن hash بس)، و outbox، و dispatcher مبيبعتش غير لـ target ليه sender (مفيش)، ومن غير route | قرار Karim |
| D80 | رفع Microsoft.Extensions.Identity.Core وباكدجات ASP.NET Core لـ 11.0.1، وتثبيت Microsoft.Bcl.Cryptography على 10.0.16 (transitive pinning)؛ EF Core فاضل 11.0.0 | تحذيرات 10 ديسمبر وقّفت الـ restore؛ بموافقة Karim |

## 4.4) اقتراحات للقرارات المعلّقة (القرار لـ Karim)

**P1 — إغلاق مستخدم عنده طلبات أو حجوزات مفتوحة: اتقرر واتنفذ** (feature/user-hold): الإغلاق بيترفض 409 `ID.User.HasOpenRequests` بعدد الطلبات والحجوزات المفتوحة (OnHold محسوب)، والفريق يلغيها الأول. وإيقاف المستخدم بيعلّق طلباته (D50–D60).

**P2 — استرجاع مستخدم متجره اتوقف معاه.** الاقتراح: `POST /api/admin/users/{id}/restore` لتاجر متجره Suspended، **واتوقف مع الحساب** (آخر سطر في سجل حالة المتجر نفس سبب ونفس وقت إيقاف الحساب)، يعدّي على `RestoreStoreAndOwnerCommand` الموجود (نفس منطق `restore-with-owner`). لو المتجر اتوقف لوحده لسبب تاني، الحساب بس اللي يرجع. السبب: اللي اتوقفوا مع بعض يرجعوا مع بعض، من غير ما نرجّع متجر الفريق كان موقفه لسبب مختلف.


## 5) ترتيب مقترح لتنفيذ الفجوات (خطوات صغيرة)

1. **P0 تشغيل**: قرار الاستضافة والـ reverse proxy + الأسرار (Key Vault/env) + CORS origins.
2. **P0 تخزين**: provider سحابي لـ `IObjectStorage` (S3-compatible — المزوّد محتاج قرار) + نقل `local` للـ Development بس.
3. **P0 داتا**: backup يومي للـ PostgreSQL + تجربة restore موثّقة.
4. ~~إدارة المستخدمين~~ (`users.manage`) — **اتعملت**، فاضل قرارات الإغلاق مع الطلبات المفتوحة والاسترجاع مع المتجر.
5. ~~تعديل البروفايل للعميل~~ — **اتعمل**.
6. ~~إشعارات الرد~~ — **اتعملت** (داخل التطبيق): موافقة/رفض المتجر والمنتج والعرض للتاجر، وتغيير حالة طلب الشراء للعميل + طلب جديد للتاجر (زي Bookables).
7. ~~إعدادات المنصة~~ — **اتعملت**.
8. ~~ربط أسهل `GET /api/admin/merchants?unlinked=true`~~ — **اتعمل**.
9. ~~Dashboard summary~~ — **اتعمل** للفريق والتاجر.
10. **مزوّد SMS/WhatsApp** + تأكيد التليفون.
11. **Docker إنتاج**: `USER app`، compose/manifest للإنتاج، خطوة migrations في الـ deploy.
12. **Reviews للفريق** (`GET admin/reviews`) + `?currency=` للتقدير + قرار If-Match.
13. قرارات مفتوحة: Trips/Hotels/Restaurants، التاجر يطلب متجر، حذف الحساب.
