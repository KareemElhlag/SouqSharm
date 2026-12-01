# 13 — الشغل الدوري والـ CI (S0: مراجعة L2 و H4)

> الطلب: `.kmg/requests/20261201-2236-s0-l2-github-actions-ci-h4-kmg`. الخطة المعتمدة: شريحة S0.

## H4 — تنظيف جداول Identity (`IdentityCleanup`)
`src/Modules/Identity/SouqSharm.Identity.Infrastructure/Maintenance/IdentityCleanup.cs` — `BackgroundService` بيشتغل بعد دقيقتين من التشغيل وبعدين كل 24 ساعة، والوقت من `IClock`.

| الجدول | بيتمسح إمتى | ليه آمن |
|---|---|---|
| `refresh_tokens` | `expires_at_utc` أقدم من فترة الاحتفاظ | التوكن المنتهي عمره ما يتصرف، فاكتشاف إعادة الاستخدام مش بيخسر حاجة |
| `user_sessions` | انتهت أو اتلغت من أقدم من فترة الاحتفاظ | التوكنات بتاعتها بتتمسح معاها (FK cascade) |
| `one_time_codes` | `expires_at_utc` أقدم من فترة الاحتفاظ | حدود الإرسال بتبص على آخر ساعة بس |
| `users` (تسجيلات مهجورة) | مش متأكد، ما دخلش ولا مرة، واتعمل من أكتر من `Identity:Registration:UnverifiedAccountTtlDays` | نفس قاعدة `User.IsAbandonedRegistration`، والمسح Soft delete + Audit زي `AccountRegistrar` |

**سباق معروف ومقبول:** لو مستخدم أكد إيميله في نفس لحظة التنظيف، الحفظ بيصطدم بالـ Row version، فالحساب مابيتمسحش والتشغيل بيسجل خطأ ويتعاد بكرة. لو فيه أكتر من instance، المسح idempotent والتصادم بنفس الشكل الآمن.

جدول الـ Audit **مش** بيتمسح (دليل؛ سياسة الاحتفاظ بتاعته بعدين). اللوج فيه أعداد بس، من غير إيميلات أو أرقام.

الإعدادات (`appsettings.json`، قسم `Identity:Cleanup`): `Enabled` (true)، `RetentionDays` (30)، `AbandonedBatchSize` (500 لكل تشغيل). `Enabled=false` بيوقفه من غير Deploy.

الاختبارات: `tests/SouqSharm.Identity.Infrastructure.Tests/IdentityCleanupTests.cs` (PostgreSQL حقيقية): صفوف قبل وبعد الحد لكل قاعدة، الـ cascade، التسجيل المهجور بيتعمله Soft delete والمتأكد والجديد بيفضلوا، والتشغيل التاني مابيمسحش حاجة.

## L2 — GitHub Actions (`.github/workflows/ci.yml` في جذر الريبو)
بيشتغل على push لـ `main`/`develop`/`feature/**` وعلى أي Pull request بيلمس `SouqSharm-BackEnd/**`:
1. .NET من `global.json` (preview).
2. Restore + `dotnet tool restore`.
3. Build بـ Release والتحذيرات أخطاء (نفس `Directory.Build.props`).
4. كل الاختبارات (Testcontainers بيشغل PostgreSQL على Docker بتاع الـ runner) + رفع ملفات `.trx`.
5. `dotnet format --verify-no-changes`.
6. `dotnet list package --vulnerable --include-transitive` ويفشل لو فيه أي باكدج.
7. `has-pending-model-changes` لكل DbContext — بيتخطى الـ context اللي مالوش Migrations لحد ما C1 يتدمج.

مش موجود في الـ CI: `kmg verify --full` (الأداة في ريبو منفصل على جهاز Karim).
