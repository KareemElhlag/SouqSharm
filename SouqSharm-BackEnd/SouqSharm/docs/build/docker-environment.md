# بيئة Docker المحلية (Migrations + Tests من غير SDK ولا PostgreSQL على الجهاز)

> الطلب: `.kmg/requests/20261202-1447-prepare-a-complete-docker-based-local-en`. الملفات في جذر الريبو.

## المطلوب
Docker Desktop شغال (Linux containers). مفيش .NET SDK ولا PostgreSQL محتاجين يتثبتوا.

## الملفات
| الملف | الدور |
|---|---|
| `docker-compose.yml` (جذر الريبو، project `souqsharm-devenv`) | `postgres` (PostgreSQL 18 alpine، volume `pgdata`، healthcheck، `127.0.0.1:5434`) + `tools` (profile `tools`) |
| `.env.example` → `.env` | بيانات الدخول المحلية (`.env` في `.gitignore`، والسكريبتات بتنسخه أول مرة) |
| `docker/tools/Dockerfile` | `mcr.microsoft.com/dotnet/sdk:<global.json>` (حالياً `11.0.100` GA) + NuGet cache في volume `nuget` |
| `docker/tools/tools.sh` | **مصدر الحقيقة لخطوات التحقق** (`migrations`، `test`، `verify`، `shell`) |
| `scripts/docker-up.ps1` | تشغيل PostgreSQL وانتظار healthy + بناء صورة الأدوات |
| `scripts/docker-migrations.ps1` | Migrations كاملة على قاعدة مؤقتة |
| `scripts/docker-test.ps1` | كل الاختبارات |
| `scripts/docker-down.ps1` | إيقاف (و `-Volumes` يمسح بيانات البيئة دي بس) |
| `scripts/verify-local.ps1` | الكل بالترتيب: migrations → tests → format + vulnerable |

`SouqSharm-BackEnd/SouqSharm/docker-compose.yml` (قاعدة تطوير الـ API على 5433 + Seq) مالهاش علاقة بالبيئة دي ومش بتتلمس.

## الأوامر (PowerShell من جذر الريبو)
```powershell
cd C:\Users\hp\source\repos\SouqSharm
powershell -ExecutionPolicy Bypass -File scripts/verify-local.ps1      # كل حاجة
# أو خطوة خطوة:
powershell -ExecutionPolicy Bypass -File scripts/docker-up.ps1
powershell -ExecutionPolicy Bypass -File scripts/docker-migrations.ps1
powershell -ExecutionPolicy Bypass -File scripts/docker-test.ps1
powershell -ExecutionPolicy Bypass -File scripts/docker-down.ps1        # -Volumes لمسح البيانات والـ cache
```

## اللي بيحصل في `docker-migrations.ps1`
1. `docker-up` (PostgreSQL healthy + صورة الأدوات).
2. `createdb souqsharm_migcheck_<timestamp>` جوه PostgreSQL بتاع البيئة دي بس.
3. جوه `tools`: نسخ المصادر لـ `/work` من غير `bin/obj` → restore → build → `migrations add InitialCreate` لكل context (لو مش موجودة) → `has-pending-model-changes` → `migrations script` لـ `.kmg/temp/migrations-sql/<Context>.sql` → نسخ فولدرات Migrations بس للريبو → `database update` مرة أولى → مرة تانية لازم تقول "No migrations were applied" → `migrations list`.
4. طباعة الـ schemas والجداول، وبعدين `dropdb` للقاعدة المؤقتة (حتى لو حصل فشل). السكريبت بيرفض أي اسم مش `souqsharm_migcheck_*`.

| Context | Schema | Migrations |
|---|---|---|
| `AccountsDbContext` | `identity` | `src/Modules/Identity/SouqSharm.Identity.Infrastructure/Persistence/Migrations` |
| `NotificationCenterDbContext` | `notifications` | `src/SharedServices/NotificationCenter/...Infrastructure/Persistence/Migrations` |
| `AuditDbContext` | `audit` | `src/SharedKernel/SouqSharm.SharedKernel.Infrastructure/Auditing/Migrations` |

## النتيجة المتوقعة
```
=== SUMMARY
copy sources to the container                                  OK
restore (tools + packages)                                     OK
build                                                          OK
migrations add InitialCreate AccountsDbContext                 OK
migrations add InitialCreate NotificationCenterDbContext       OK
migrations add InitialCreate AuditDbContext                    OK
no pending model changes AccountsDbContext                     OK   (×3)
SQL script ... -> .kmg/temp/migrations-sql/...sql              OK   (×3)
database update #1 ...                                         OK   (×3)
database update #2 is a no-op ...                              OK   (×3)
migrations list ...                                            OK   (×3)
RESULT: OK
```
الـ Schemas: `audit`، `identity`، `notifications`، `public`. الجداول: `audit.audit_entries`؛ `identity.activity_types, individual_addresses, individuals, job_seeker_profiles, one_time_codes, refresh_tokens, staff_members, store_activities, stores, user_sessions, users`؛ `notifications.notifications, outbox_messages`؛ و `__EFMigrationsHistory` في كل schema.

الاختبارات: `Passed! ... Total: 401` (أو أكتر لو اتضاف) و `RESULT: OK`. ملفات `.trx` في `.kmg/temp/test-results/`.

## تشغيل الباك إند في Docker (داتا + كود)
- **حاويتين:** `postgres` للداتا (فيها volume دايم)، و `api` للكود (`SouqSharm.Api`، profile `app`، و `docker/api/Dockerfile`).
- **أمر واحد بيعمل كل حاجة بالترتيب:**
```powershell
powershell -ExecutionPolicy Bypass -File scripts/docker-app.ps1
```
  1. PostgreSQL + صورة الأدوات.
  2. الـ migrations للـ 9 DbContexts، والسكريبت بيعمل الآتي:
     - يضيف InitialCreate للي ناقصه.
     - يتأكد إن مفيش تغييرات ناقصة.
     - يطلع الـ SQL.
     - يعمل update مرتين على داتابيز مؤقتة.
  3. `tools update-db`: الـ migrations بتتطبق على الداتابيز الأساسية (`POSTGRES_DB`).
  4. الـ api بيتبني ويشتغل، والسكريبت بيستنى `/health/ready`.
- **الـ API:** `http://127.0.0.1:5080` (`API_HOST_PORT` في `.env`).
- **الإعدادات:** الـ api شغال بإعدادات Development: مفاتيح JWT والتخزين بتاعة التطوير، ومن غير Seq. الملفات المرفوعة في volume اسمه `apidata`.
- **الإيقاف:** `docker compose --profile app down`. الداتا بتفضل موجودة، و `down -v` بيمسحها.
- **تطبيق الـ migrations لوحدها:** `docker compose --profile tools run --rm tools update-db`.

## الاختبارات و Testcontainers
الاختبارات بتعمل PostgreSQL لنفسها بـ Testcontainers. جوه `tools` الـ Docker socket متركب (`/var/run/docker.sock`) فبتعمل containers جنب بعض على نفس Docker Desktop، و `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal` بيخليها توصل للبورتات المفتوحة على الجهاز. (البديل: Test Explorer في Visual Studio، وده بيشتغل كده كده.)
تنبيه: الـ socket بيدي الـ container تحكم في Docker؛ مقبول على جهاز التطوير بس.

## مشاكل شائعة
| العرض | السبب والحل |
|---|---|
| `Docker is not running` (exit 10) | افتح Docker Desktop واستنى "Engine running". |
| `Bind for 127.0.0.1:5434 failed: port is already allocated` (exit 11) | غيّر `POSTGRES_HOST_PORT` في `.env` لبورت فاضي (مثلاً 5435). البيئة جوه الشبكة بتستخدم `postgres:5432` فمفيش حاجة تانية تتغير. |
| `manifest unknown` / فشل بناء الصورة (exit 13) | مفيش صورة `mcr.microsoft.com/dotnet/sdk:<version>` للنسخة اللي في `global.json`. استخدم نسخة SDK موجودة في `global.json` (القائمة: `https://mcr.microsoft.com/v2/dotnet/sdk/tags/list`). |
| `A compatible .NET SDK was not found` / `global.json` mismatch | النسخة في الصورة أقل من `global.json` (مع `rollForward: latestFeature` لازم نفس الـ feature band أو أعلى). أعد البناء: `docker-up.ps1` (بيقرا `global.json` كل مرة). |
| `Set POSTGRES_PASSWORD in .env` | `.env` ناقص قيمة؛ قارنه بـ `.env.example`. |
| الاختبارات بتقول `Docker/PostgreSQL is not available` وبتتخطى | الـ socket مش واصل: في Docker Desktop فعّل "Use the WSL 2 based engine" (الافتراضي)، واتأكد إن Linux containers شغالة. |
| `database update #2 is a no-op ... FAIL` | المرة التانية طبقت migration تانية: غالباً model اتغير بعد التوليد؛ شوف `has-pending-model-changes`. |
| اختبارات بطيئة أول مرة | أول restore بيملأ volume `nuget`؛ المرات اللي بعدها أسرع. |

## مصدر الحقيقة
`docker/tools/tools.sh` هو اللي فيه الخطوات؛ سكريبتات `scripts/*.ps1` بتشغّل containers بس، و `scripts/verify-local.ps1` بقى هو التحقق المحلي الوحيد (القديم اللي كان في `SouqSharm-BackEnd/SouqSharm/scripts/` اتشال). الـ CI (`.github/workflows/ci.yml`) لسه بخطواته الخاصة على GitHub runner؛ ممكن بعدين يشغّل نفس `tools.sh`.
