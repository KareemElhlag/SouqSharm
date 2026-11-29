# 00 — خطة بناء الأساس

> **الحالة:** معتمدة — 2026-11-27 · **المسؤول:** Karim Elhlag · **المنصة:** .NET 11 / C# 15

## الهدف

بناء أساس Backend لـ SouqSharm على هيئة **Modular Monolith**: نواة مشتركة (SharedKernel)، موديولز مستقلة، طبقة استضافة واحدة، وتوثيق بناء واختبارات يتحدث مع كل مرحلة.

## الهيكل

```
SouqSharm/
├── SouqSharm.slnx
├── global.json · Directory.Build.props · Directory.Packages.props · .editorconfig
├── src/
│   ├── SharedKernel/SouqSharm.SharedKernel
│   ├── Modules/<Module>/{Domain, Application, Infrastructure, Contracts}
│   └── Hosting/{SouqSharm.Api, SouqSharm.Workers*}
├── tests/
└── docs/{build, testing}
```
`*` لاحقاً عند الحاجة.

## قواعد الاعتماديات

| المشروع | يعتمد على | ممنوع |
|---|---|---|
| SharedKernel | لا شيء | EF Core، ASP.NET، أي مشروع |
| Module.Domain | SharedKernel | Infrastructure، موديولز أخرى |
| Module.Application | Domain، Contracts لموديولز أخرى | Infrastructure |
| Module.Infrastructure | Application | Domain موديول آخر |
| Hosting.Api | كل الموديولز (تسجيل فقط) | Business Logic |

## المراحل ومتابعة التنفيذ

| # | المرحلة | الحالة | التوثيق |
|---|---|---|---|
| 0 | Setup: الحل والإعدادات المركزية | ✅ تم | [01-solution-structure](01-solution-structure.md)، [ADR-0001](adr/0001-modular-monolith.md)، [ADR-0002](adr/0002-dotnet-11.md) |
| 1 | SharedKernel | ✅ تم | [02-shared-kernel](02-shared-kernel.md)، [ADR-0003](adr/0003-result-pattern.md) |
| 2 | Unit Tests للـ Kernel | ✅ تم | [testing/00](../testing/00-testing-strategy.md)، [testing/01](../testing/01-unit-tests.md) |
| 3 | Hosting: Api (Health، OpenAPI، ProblemDetails) | ✅ تم (هيكل أساسي) | [04-hosting-config](04-hosting-config.md) |
| 4 | Architecture Tests | ✅ تم (21 اختبار) | [testing/03](../testing/03-architecture-tests.md) |
| 4.1 | مركز الأخطاء (Catalog + Global Exception Handler) | ✅ تم | [05-error-catalog](05-error-catalog.md) |
| 4.2 | البنية المشتركة: Api.Shared، SharedKernel.Infrastructure، SharedServices.Contracts، Middlewares، Validation، IModule، Interceptors، Paging، Providers | ✅ تم | [ArchitectureDesigns](../ArchitectureDesigns/README.md)، [SoftwareDesigns](../SoftwareDesigns/README.md) |
| 4.3 | PostgreSQL (`ModuleDbContext` + `AddModuleDbContext` + docker-compose) و Handlers من غير MediatR | ✅ تم | [ADR-0004](adr/0004-postgresql.md)، [ADR-0005](adr/0005-no-mediatr.md) |
| 5 | أول موديول حقيقي | ⏳ التالي | [SoftwareDesigns/03](../SoftwareDesigns/03-api-building-blocks.md) |

> ✅ تم التحقق 2026-11-27: Build ناجح بدون تحذيرات، 37/37 اختبار ناجح، والـ Api شغال على `http://localhost:5080`. التفاصيل في [سجل البناء](build-log.md).

## قرارات مفتوحة

| القرار | الخيارات | يؤثر على |
|---|---|---|
| .NET Aspire AppHost | الآن / لاحقاً | Hosting |
| اسم البنية المشتركة | اتقرر: `SouqSharm.*` دلوقتي، ونرجعله مع المشروع التاني | — |
| العملة الأساسية | EGP (مفترض حالياً) | `Currency`، التسعير |
| Logging | built-in + HttpLogging (حالياً) / Serilog / OpenTelemetry | Hosting |

## تعريف "تم" لكل مرحلة

1. `dotnet build` بدون أخطاء أو تحذيرات (`TreatWarningsAsErrors`).
2. `dotnet test` كله ناجح.
3. ملف التوثيق الخاص بالمرحلة مكتوب ومحدّث في الجدول أعلاه.
4. سطر جديد في `build-log.md`.
