# 06 — Identity Module (الحسابات)

> **الحالة:** التصميم معتمد — 2026-11-29 · المرحلة 1 (Domain): ⏳ جارية

## القرارات المعتمدة

| # | القرار |
|---|---|
| 1 | نوعين حسابات **منفصلين**: **Individual** (يشتري، ويطلب خدمات، وممكن يبقى باحث عن عمل) و **Store** (يبيع، ويعرض، ويأجّر). الاستور **مبيشتريش ومبيدورش على شغل** |
| 2 | **نظام دخول واحد** (`users`)، و `Individual` و `Store` بيورثوا منه (EF Core **TPT**). النوع بيتحدد وقت التسجيل ومبيتغيرش |
| 3 | الباحث عن عمل **مش نوع حساب**، ده `JobSeekerProfile` اختياري للفرد |
| 4 | الاستور كل حاجة فيه مبنية على **اسمه ونشاطه**. المالك بيكتب اسمه، والاستور هو الكيان |
| 5 | الاستور **ممكن يبقى ليه أكتر من نشاط**، وكل نشاط ليه بروفايل في الموديول بتاعه، والبروفايل الكامل بيتجمع منهم |
| 6 | الأنشطة **مفتوحة للإضافة** (جدول `activity_types`)، والقايمة لسه هتكمل |
| 7 | **رقم الاستور** `SS-104382` بيتولد تلقائياً وموجود في الحساب. **الدخول حالياً: الإيميل + الباسورد** (ورقم الاستور هيتستخدم لما يبقى فيه موظفين) |
| 8 | الاستور حالياً **حساب واحد** لحد ما نحتاج أكتر |
| 9 | الكتابة (Commands) منفصلة عن القراءة (Queries)، وكل وظيفة في فولدر، وكل ملف فيه حاجة واحدة |

## السكيما `identity`

```mermaid
erDiagram
    users ||--o| individuals : "TPT"
    users ||--o| stores : "TPT"
    individuals ||--o| job_seeker_profiles : "اختياري"
    individuals ||--o{ individual_addresses : ""
    stores ||--|{ store_activities : "نشاط أو أكتر"
    activity_types ||--o{ store_activities : ""
    users ||--o{ refresh_tokens : ""
```

### `users` (الأساس المشترك)
`id` (uuid v7، PK)، و `account_type` (1 = Individual، 2 = Store)، و `email` + `normalized_email` (unique)، و `phone_number` (E.164، unique)، و `password_hash`، و `status` (Active / Suspended / Closed)، و `preferred_language`، و `email_confirmed`، و `phone_confirmed`، و `failed_login_count`، و `lockout_end_utc`، و `security_stamp`، و `last_login_at_utc` + أعمدة التدقيق والحذف المنطقي + `xmin`.

### `individuals`
`id` (PK + FK)، و `first_name`، و `last_name`، و `date_of_birth`، و `city`، و `avatar_file_key`.
**`individual_addresses`:** `id`، و `individual_id`، و `label`، و `city`، و `area`، و `street`، و `building`، و `latitude`، و `longitude`، و `is_default` (أقصى عدد 10).

### `job_seeker_profiles`
`individual_id` (PK + FK)، و `headline`، و `current_job_title`، و `bio`، و `years_of_experience`، و `expected_salary` + `currency`، و `availability`، و `resume_file_key`، و `skills` (jsonb)، و `languages` (jsonb)، و `is_visible_to_employers`.

### `stores`
`id` (PK + FK)، و `store_number` (unique، `SS-######`)، و `store_name` (jsonb، LocalizedText)، و `store_name_search`، و `owner_name`، و `commercial_registration_no`، و `tax_number`، و `logo_file_key`، و `cover_file_key`، و `city`، و `address`، و `latitude`، و `longitude`، و `verification_status`، و `submitted_at_utc`، و `verified_at_utc`، و `verified_by`، و `rejection_reason`.

### `store_activities` (نشاط أو أكتر لكل استور)
`store_id` + `activity_code` (PK مركب)، و `status`، و `profile_completed`، و `added_at_utc`، و `submitted_at_utc`، و `approved_at_utc`، و `rejection_reason`.

### `activity_types` (قايمة الأنشطة، والإضافة عليها بيانات مش كود)
`code` (PK، مثلاً `retail` أو `hotel` أو `restaurant`)، و `name` (jsonb)، و `module`، و `requires_approval`، و `is_enabled`، و `sort_order`.

### `refresh_tokens`
`id`، و `user_id`، و `token_hash` (unique)، و `expires_at_utc`، و `revoked_at_utc`، و `replaced_by_token_id`، و `created_by_ip`.

### بروفايلات الأنشطة (في موديول كل نشاط)
`marketplace.retail_store_profiles`، و `hotels.hotel_profiles`، و `food.restaurant_profiles`… كل جدول: `store_id` (PK) + حقول النشاط. حقولهم بتتكتب مع كل موديول. **البروفايل الكامل للاستور** = `stores` + كل بروفايلات أنشطته (Query بيجمعهم).

## دورات الحياة

**الاستور:**

| من | إلى | الشرط |
|---|---|---|
| Draft | PendingVerification | فيه نشاط واحد على الأقل بروفايله مكتمل |
| PendingVerification | Active | موافقة الإدارة. الأنشطة المكتملة بتتفعّل معاها |
| PendingVerification | Rejected | الإدارة رفضت، والسبب إلزامي |
| Rejected | PendingVerification | بعد ما الاستور يعدّل |
| Active | Suspended ← Active | الإدارة |
| أي حالة | Closed | نهائي |

**النشاط:** Draft ← (البروفايل اكتمل) ← PendingApproval ← Active أو Rejected. لو الاستور Active والنشاط ميحتاجش موافقة (`requires_approval = false`)، بيتفعّل على طول.

**الدخول:** 5 محاولات فاشلة ← القفل 15 دقيقة. تغيير الباسورد بيغيّر `security_stamp`، فكل الجلسات القديمة بتتلغي.

## الهيكل

```
src/Modules/Identity/
├── SouqSharm.Identity.Domain/          Users · Individuals · JobSeekers · Stores · Activities · ValueObjects · Errors
├── SouqSharm.Identity.Application/     <Area>/<Feature>/  Command|Query · Handler · Validator · Response
├── SouqSharm.Identity.Infrastructure/  Persistence · Security (Hasher, JWT) · Endpoints · IdentityModule
└── SouqSharm.Identity.Contracts/       Integration events · IIdentityApi
```

## المراحل

| # | المرحلة | الحالة |
|---|---|---|
| 1 | Domain: الكيانات، والـ Value objects، ودورات الحياة، والأحداث، وكتالوج أخطاء `ID.*` + Unit tests | ⏳ |
| 2 | Persistence: `IdentityDbContext` (TPT)، والإعدادات، و Migration، والـ Repositories، و Read DB، و Seed لـ `activity_types` | |
| 3 | الكتابة: Register (فرد/استور)، و Login، و Refresh، و Logout، و ChangePassword، والبروفايلات، والعناوين، والأنشطة، وإرسال الاستور للمراجعة | |
| 4 | القراءة: GetMe، وبروفايل الاستور الكامل، وبحث الباحثين عن عمل (Paging) | |
| 5 | Hosting: JWT، و `ICurrentUser`، و `ICurrentBusiness`، و Policies (`IndividualOnly` و `ActiveStoreOnly`)، و Rate limit | |
| 6 | Admin: مراجعة الاستورات والأنشطة | |
| لاحقاً | OTP، و Reset password، والدخول الاجتماعي، وموظفين الاستور بدخول رقم الاستور | |

## قرارات مفتوحة
- السجل التجاري إلزامي قبل الإرسال للمراجعة؟
- قايمة `activity_types` الكاملة، ومين منهم محتاج موافقة.
