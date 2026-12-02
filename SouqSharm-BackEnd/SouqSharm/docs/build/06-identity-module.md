# 06 — Identity Module (الحسابات)

> **الحالة:** التصميم معتمد — 2026-11-29 · المرحلة 1 (Domain): ✅ تمت (41 اختبار) · المرحلة 2 (Persistence): ✅ تمت (7 اختبارات PostgreSQL) · المرحلة 3: ✅ التسجيل ([07](07-registration.md)) + الدخول والتوكنز والـ Sessions ([08](08-authentication.md)) · OTP والباسورد ✅ ([09](09-otp-and-passwords.md)) · الـ API بقى Controllers

## القرارات المعتمدة

| # | القرار |
|---|---|
| 1 | أنواع الحسابات: **Individual** (يشتري، ويطلب خدمات، وممكن يبقى باحث عن عمل)، و **Merchant** (بيدير متجر واحد في موديول Stores بعد ما الفريق يربطه)، و **Staff** (الفريق). المتجر **مش حساب** ([ADR-0012](adr/0012-stores-module-and-merchants.md)) |
| 2 | **نظام دخول واحد** (`users`)، و `Individual` و `Merchant` و `StaffMember` بيورثوا منه (EF Core **TPT**). النوع بيتحدد وقت التسجيل ومبيتغيرش |
| 3 | الباحث عن عمل **مش نوع حساب**، ده `JobSeekerProfile` اختياري للفرد |
| 4 | التاجر بيسجل بإيميل أو تليفون (واحد على الأقل). الفرد والفريق: الاتنين مطلوبين |
| 5 | المتجر ورقمه (`SS-######`) وفئته وحالاته في موديول Stores ([15](15-stores-domain.md)، [16](16-marketplace-core.md)) |
| 6 | الكتابة (Commands) منفصلة عن القراءة (Queries)، وكل وظيفة في فولدر، وكل ملف فيه حاجة واحدة |

## السكيما `identity`

```mermaid
erDiagram
    users ||--o| individuals : "TPT"
    users ||--o| merchants : "TPT"
    users ||--o| staff_members : "TPT"
    individuals ||--o| job_seeker_profiles : "اختياري"
    individuals ||--o{ individual_addresses : ""
    users ||--o{ refresh_tokens : ""
```

### `users` (الأساس المشترك)
`id` (uuid v7، PK)، و `account_type` (Individual / Staff / Merchant)، و `email` (citext، unique، فاضي مسموح للتاجر)، و `phone_number` (E.164، unique، فاضي مسموح للتاجر)، و `password_hash`، و `status` (Active / Suspended / Closed)، و `preferred_language`، و `email_confirmed`، و `phone_confirmed`، و `failed_login_count`، و `lockout_end_utc`، و `security_stamp`، و `last_login_at_utc` + أعمدة التدقيق والحذف المنطقي + `xmin`.

### `individuals`
`id` (PK + FK)، و `first_name`، و `last_name`، و `date_of_birth`، و `city`، و `avatar_file_key`.
**`individual_addresses`:** `id`، و `individual_id`، و `label`، و `city`، و `area`، و `street`، و `building`، و `latitude`، و `longitude`، و `is_default` (أقصى عدد 10).

### `job_seeker_profiles`
`individual_id` (PK + FK)، و `headline`، و `current_job_title`، و `bio`، و `years_of_experience`، و `expected_salary` + `currency`، و `availability`، و `resume_file_key`، و `skills` (jsonb)، و `languages` (jsonb)، و `is_visible_to_employers`.

### `merchants`
`id` (PK + FK)، و `first_name`، و `last_name`. المتجر نفسه في `stores.stores`، والربط في `stores.store_memberships`.

### `refresh_tokens`
`id`، و `user_id`، و `token_hash` (unique)، و `expires_at_utc`، و `revoked_at_utc`، و `replaced_by_token_id`، و `created_by_ip`.

## دورات الحياة

**الحساب:** Active ← Suspended (بسبب وفاعل، والجلسات بتتقفل) ← Active، و Closed نهائي.

**الدخول:** 5 محاولات فاشلة ← القفل 15 دقيقة. تغيير الباسورد بيغيّر `security_stamp`، فكل الجلسات القديمة بتتلغي.

## الهيكل

```
src/Modules/Identity/
├── SouqSharm.Identity.Domain/          Users · Individuals · Merchants · Staff · JobSeekers · ValueObjects · Errors
├── SouqSharm.Identity.Application/     Abstractions (Ports) · <Area>/<Feature>/  Command · Handler · Validator · Response
├── SouqSharm.Identity.Infrastructure/  Persistence · Repositories · Security (Hasher, JWT) · Phones
├── SouqSharm.Identity.Api/             IdentityModule · Controllers · Security (JWT, Cookies, CSRF) — HTTP بس
└── SouqSharm.Identity.Contracts/       IAccountDirectory · IAccountSuspension (لموديولات تانية)
```

## المرحلة 1 — اللي اتنفذ (`SouqSharm.Identity.Domain`)

| الفولدر | المحتوى |
|---|---|
| `ValueObjects/` | `Email` (المقارنة من غير ما الحروف الكبيرة والصغيرة تفرق)، و `PhoneNumber` (E.164، وبيشيل المسافات، و `00` بيتحول لـ `+`)، و `PersonName` |
| `Users/` | `User` (abstract): القفل بعد 5 محاولات لمدة 15 دقيقة، و `EnsureCanSignIn`، وتغيير الباسورد (بيغيّر الـ SecurityStamp)، و Suspend و Reactivate و Close + `UserId`، و `AccountType`، و `UserStatus` |
| `Individuals/` | `Individual : User`: البروفايل، والعناوين (أقصى 10، وأول عنوان هو الافتراضي، ولو اتمسح الافتراضي اللي بعده بياخد مكانه)، و `StartJobSeeking` و `UpdateJobSeekerProfile` |
| `JobSeekers/` | `JobSeekerProfile` (1:1 مع الفرد): عنوان مهني إلزامي، والخبرة من 0 لـ 60، وأقصى 50 مهارة من غير تكرار |
| `Merchants/` | `Merchant : User`: التسجيل بإيميل أو تليفون، والاسم |
| `Errors/` | `IdentityErrorCodes` + `Identity.errors.json` (31 مفتاح `ID.*` بالتلات لغات) |

القرار: **الدومين بيستقبل الـ PasswordHash بس**، والـ Hashing بيتعمل في الـ Infrastructure.

## المرحلة 2 — اللي اتنفذ (Persistence)

**`SouqSharm.Identity.Application/Abstractions`** (Ports بس، من غير EF):
`IIdentityUnitOfWork`، و `IUserRepository` (أي حساب: GetById، GetByEmail، EmailExists، PhoneExists)، و `IIndividualRepository`، و `IMerchantRepository`، و `IStaffRepository`.

**`SouqSharm.Identity.Infrastructure`**:

| الجزء | التفاصيل |
|---|---|
| `AccountsDbContext` (كان `IdentityDbContext`، اتغير 2026-12-01 عشان ميتلخبطش مع ASP.NET Core Identity اللي مش بنستخدمه) | Schema `identity`، وارث `ModuleDbContext`، وبيطبق `IIdentityUnitOfWork`. Converters للـ Value objects عن طريق Conventions. Extension `citext` |
| TPT | `users` (بيانات الدخول المشتركة) + `individuals` + `merchants` + `staff_members`، كل واحد صف بنفس الـ id |
| `users` | `email` من نوع `citext` (البحث والتفرد من غير ما الحروف تفرق)، و Unique لـ email و phone بين الحسابات غير المحذوفة (`is_deleted = false`) |
| `individual_addresses` | جدول أبناء، والحذف Cascade |
| `job_seeker_profiles` | المفتاح = `individual_id`. المهارات واللغات `text[]`. الراتب المتوقع عمودين (`expected_salary_amount` و `expected_salary_currency`) |
| Repositories | `EfRepository` المشترك + Include للأبناء. `IUserRepository` بيرجع `Individual` أو `Merchant` أو `StaffMember` حسب الصف |
| `AddIdentityInfrastructure` | تسجيل كل ده في الـ DI (لسه مش متوصل في `Program.cs`، هيتوصل مع الـ Endpoints في المرحلة 3) |

**الـ Migration الأولى** (الأداة متثبتة في `.config/dotnet-tools.json`):

```bash
dotnet tool restore
dotnet ef migrations add InitialIdentity \
  --project src/Modules/Identity/SouqSharm.Identity.Infrastructure \
  --output-dir Persistence/Migrations
docker compose up -d
dotnet ef database update --project src/Modules/Identity/SouqSharm.Identity.Infrastructure
```
الـ `AccountsDbContextFactory` بيستخدم `SOUQSHARM_CONNECTION` لو موجود، وإلا قاعدة الـ docker-compose المحلية.

الـ Optimistic concurrency: `xmin` على كل Aggregate ([12](12-concurrency-and-transactions.md)).

## المراحل

| # | المرحلة | الحالة |
|---|---|---|
| 1 | Domain: الكيانات، والـ Value objects، ودورات الحياة، والأحداث، وكتالوج أخطاء `ID.*` + Unit tests | ✅ 2026-11-29 |
| 2 | Persistence: `AccountsDbContext` (TPT)، والإعدادات، والـ Repositories. الـ Migration الأولى بتتعمل بالأمر اللي تحت | ✅ 2026-11-29 |
| 3 | الكتابة: Register ✅، و Login ✅، و Refresh ✅، و Logout ✅ (والـ Sessions ✅)، و و Refresh، و Logout، و ChangePassword، والبروفايلات، والعناوين | |
| 4 | القراءة: GetMe، وبحث الباحثين عن عمل (Paging) | |
| 5 | Hosting: JWT، و `ICurrentUser`، و Policies (`Individual` و `Merchant` و `Staff` و `Verified`)، و Rate limit | ✅ |
| 6 | Admin: إيقاف الحسابات بسبب وفاعل ([16](16-marketplace-core.md)). مراجعة المتاجر بقت في Stores | |
| لاحقاً | الدخول الاجتماعي | |

## قرارات مفتوحة
- السجل التجاري للتاجر: مش إلزامي حالياً.
