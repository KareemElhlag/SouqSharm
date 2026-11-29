# ADR-0004 — PostgreSQL

- **الحالة:** مقبول · **التاريخ:** 2026-11-29

## القرار
- قاعدة البيانات **PostgreSQL** (الإصدار 18) عن طريق **Npgsql.EntityFrameworkCore.PostgreSQL 11**.
- **قاعدة بيانات واحدة، و Schema لكل موديول.** جدول تاريخ الـ Migrations جوه نفس الـ Schema.
- Connection string واحد اسمه `ConnectionStrings:SouqSharm`. في الإنتاج بيجي من Environment variable اسمه `ConnectionStrings__SouqSharm`، **مش** من الملفات.
- للتطوير المحلي: `docker-compose.yml` بيشغّل PostgreSQL 18 على المنفذ 5433.

## الأسباب
- مجاني ومفتوح المصدر، ومن غير تكلفة ترخيص لما النظام يكبر.
- دعم قوي لـ JSON و Full-text search و PostGIS، وكلها محتاجينها للبحث والخرائط بعدين.
- مدعوم عند كل مزودين السحابة، و Npgsql من أحسن مزودين EF Core.

## النتائج
- ➕ `ModuleDbContext` و `AddModuleDbContext` بيوحّدوا الإعداد: Schema، و Retry، و Interceptors، و Health check.
- ➖ `EnableRetryOnFailure` معناه إن الـ Transaction اليدوي لازم يتلف في `Database.CreateExecutionStrategy()`.
- ✅ اتأكدنا منه: اختبار على PostgreSQL 18 حقيقية عن طريق Testcontainers (`PostgresTests`).
