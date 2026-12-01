# 06 — Identity Module (الحسابات)

> **الحالة:** التصميم معتمد — 2026-11-29 · المرحلة 1 (Domain): ✅ تمت (41 اختبار) · المرحلة 2 (Persistence): ✅ تمت (7 اختبارات PostgreSQL) · المرحلة 3: ✅ التسجيل ([07](07-registration.md)) + الدخول والتوكنز والـ Sessions ([08](08-authentication.md)) · OTP والباسورد ✅ ([09](09-otp-and-passwords.md)) · الـ API بقى Controllers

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
├── SouqSharm.Identity.Application/     Abstractions (Ports) · <Area>/<Feature>/  Command · Handler · Validator · Response
├── SouqSharm.Identity.Infrastructure/  Persistence · Repositories · Security (Hasher, JWT) · Phones
├── SouqSharm.Identity.Api/             IdentityModule · Controllers · Security (JWT, Cookies, CSRF) — HTTP بس
└── SouqSharm.Identity.Contracts/       Integration events · IIdentityApi
```

## المرحلة 1 — اللي اتنفذ (`SouqSharm.Identity.Domain`)

| الفولدر | المحتوى |
|---|---|
| `ValueObjects/` | `Email` (المقارنة من غير ما الحروف الكبيرة والصغيرة تفرق)، و `PhoneNumber` (E.164، وبيشيل المسافات، و `00` بيتحول لـ `+`)، و `PersonName`، و `StoreNumber` (`SS-######` من Sequence)، و `ActivityCode` |
| `Users/` | `User` (abstract): القفل بعد 5 محاولات لمدة 15 دقيقة، و `EnsureCanSignIn`، وتغيير الباسورد (بيغيّر الـ SecurityStamp)، و Suspend و Reactivate و Close + `UserId`، و `AccountType`، و `UserStatus` |
| `Individuals/` | `Individual : User`: البروفايل، والعناوين (أقصى 10، وأول عنوان هو الافتراضي، ولو اتمسح الافتراضي اللي بعده بياخد مكانه)، و `StartJobSeeking` و `UpdateJobSeekerProfile` |
| `JobSeekers/` | `JobSeekerProfile` (1:1 مع الفرد): عنوان مهني إلزامي، والخبرة من 0 لـ 60، وأقصى 50 مهارة من غير تكرار |
| `Stores/` | `Store : User`: التسجيل بأول نشاط، وإضافة الأنشطة (أقصى 10)، ودورة التوثيق كاملة، والموافقة على كل نشاط، و `CanOperate(activity)` |
| `Errors/` | `IdentityErrorCodes` + `Identity.errors.json` (31 مفتاح `ID.*` بالتلات لغات) |

القرار: **الدومين بيستقبل الـ PasswordHash بس**، والـ Hashing بيتعمل في الـ Infrastructure.

## المرحلة 2 — اللي اتنفذ (Persistence)

**`SouqSharm.Identity.Application/Abstractions`** (Ports بس، من غير EF):
`IIdentityUnitOfWork`، و `IUserRepository` (أي حساب: GetById، GetByEmail، EmailExists، PhoneExists)، و `IIndividualRepository`، و `IStoreRepository` (+ `GetByStoreNumberAsync` و `NextStoreNumberAsync`)، و `IActivityTypeReader`.

**`SouqSharm.Identity.Infrastructure`**:

| الجزء | التفاصيل |
|---|---|
| `AccountsDbContext` (كان `IdentityDbContext`، اتغير 2026-12-01 عشان ميتلخبطش مع ASP.NET Core Identity اللي مش بنستخدمه) | Schema `identity`، وارث `ModuleDbContext`، وبيطبق `IIdentityUnitOfWork`. Converters للـ Value objects عن طريق Conventions. Extension `citext`. Sequence `store_number_seq` بتبدأ من 100001 (`SS-100001`) |
| TPT | `users` (بيانات الدخول المشتركة) + `individuals` + `stores`، كل واحد صف بنفس الـ id |
| `users` | `email` من نوع `citext` (البحث والتفرد من غير ما الحروف تفرق)، و Unique لـ email و phone بين الحسابات غير المحذوفة (`is_deleted = false`) |
| `individual_addresses` | جدول أبناء، والحذف Cascade |
| `job_seeker_profiles` | المفتاح = `individual_id`. المهارات واللغات `text[]`. الراتب المتوقع عمودين (`expected_salary_amount` و `expected_salary_currency`) |
| `stores` | `store_name` من نوع `jsonb` (`{"ar":"…","en":"…"}`)، و Unique لـ `store_number`، و Index لطابور المراجعة (الحالة + وقت الإرسال) |
| `store_activities` | المفتاح (`store_id`, `activity_code`)، و FK على `activity_types` (مفيش نشاط مش معروف) |
| `activity_types` | Seed: retail، restaurant، services، rentals، hotel، tours — **كلهم محتاجين موافقة**، والأسماء بالتلات لغات |
| Repositories | `EfRepository` المشترك + Include للأبناء. `IUserRepository` بيرجع `Individual` أو `Store` حسب الصف |
| `NextStoreNumberAsync` | `nextval` من الـ Sequence، وبيشتغل جوه الـ Transaction لو فيه واحدة مفتوحة |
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

**مؤجل:** الـ Optimistic concurrency (مع TPT، الـ `xmin` بتاع جدول `users` مش بيتغير لما يتعدل جدول `stores` لوحده؛ هنحطها بعمود Version يدوي لما نحتاجها). والحالات اللي فيها سباق بتستخدم `Serializable` دلوقتي.

## المراحل

| # | المرحلة | الحالة |
|---|---|---|
| 1 | Domain: الكيانات، والـ Value objects، ودورات الحياة، والأحداث، وكتالوج أخطاء `ID.*` + Unit tests | ✅ 2026-11-29 |
| 2 | Persistence: `AccountsDbContext` (TPT)، والإعدادات، والـ Repositories، و Seed لـ `activity_types`، و Sequence لرقم الاستور. الـ Migration الأولى بتتعمل بالأمر اللي تحت | ✅ 2026-11-29 |
| 3 | الكتابة: Register ✅، و Login ✅، و Refresh ✅، و Logout ✅ (والـ Sessions ✅)، و و Refresh، و Logout، و ChangePassword، والبروفايلات، والعناوين، والأنشطة، وإرسال الاستور للمراجعة | |
| 4 | القراءة: GetMe، وبروفايل الاستور الكامل، وبحث الباحثين عن عمل (Paging) | |
| 5 | Hosting: JWT، و `ICurrentUser`، و `ICurrentBusiness`، و Policies (`IndividualOnly` و `ActiveStoreOnly`)، و Rate limit | |
| 6 | Admin: مراجعة الاستورات والأنشطة | |
| لاحقاً | OTP، و Reset password، والدخول الاجتماعي، وموظفين الاستور بدخول رقم الاستور | |

## قرارات مفتوحة
- السجل التجاري: **مش إلزامي حالياً** (مبدئي).
- قايمة `activity_types`: الستة اللي فوق، وكلهم محتاجين موافقة (مبدئي، والإضافة بيانات مش كود).
