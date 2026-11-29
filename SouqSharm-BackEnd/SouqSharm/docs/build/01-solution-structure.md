# 01 — هيكل الحل

## ملفات الجذر

| الملف | الدور |
|---|---|
| `SouqSharm.slnx` | ملف الحل بالصيغة الجديدة (XML). بيحل محل `SouqSharm.sln` القديم. |
| `global.json` | يثبّت SDK على `11.0.100` مع `rollForward: latestFeature` (يقبل أي 11.0.x أحدث). |
| `Directory.Build.props` | إعدادات مشتركة لكل المشاريع: `net11.0`، Nullable، ImplicitUsings، `TreatWarningsAsErrors`، AnalysisLevel. أي `.csproj` مش محتاج يكررها. |
| `Directory.Packages.props` | Central Package Management: كل إصدارات NuGet في مكان واحد؛ الـ `.csproj` بيكتب `PackageReference` بدون Version. |
| `.editorconfig` | أسلوب الكود (file-scoped namespaces، `_camelCase` للحقول الخاصة...). |
| `.gitignore` | يستبعد `bin/ obj/ .vs/` والإعدادات المحلية. |

## المشاريع الحالية

التفاصيل والاعتماديات المسموحة: [ArchitectureDesigns/01](../ArchitectureDesigns/01-system-overview.md).

| المشروع | النوع | المسار |
|---|---|---|
| `SouqSharm.SharedKernel` | Class Library (BCL بس) | `src/SharedKernel/SouqSharm.SharedKernel` |
| `SouqSharm.SharedKernel.Infrastructure` | Class Library (EF Core) | `src/SharedKernel/SouqSharm.SharedKernel.Infrastructure` |
| `SouqSharm.SharedServices.Contracts` | Class Library | `src/SharedServices/SouqSharm.SharedServices.Contracts` |
| `SouqSharm.Api.Shared` | Class Library (ASP.NET) | `src/Hosting/SouqSharm.Api.Shared` |
| `SouqSharm.Api` | ASP.NET Core Web | `src/Hosting/SouqSharm.Api` |
| `SouqSharm.SharedKernel.UnitTests` | xUnit v3 | `tests/` |
| `SouqSharm.SharedKernel.Infrastructure.Tests` | xUnit v3 + SQLite | `tests/` |
| `SouqSharm.Api.IntegrationTests` | xUnit v3 + WebApplicationFactory | `tests/` |
| `SouqSharm.ArchitectureTests` | xUnit v3 | `tests/` |

## التسمية

- المشاريع: `SouqSharm.<Area>` أو `SouqSharm.<Module>.<Layer>`.
- الـ Namespace = اسم المشروع + مسار الفولدر.
- مشاريع الاختبار: `<Project>.UnitTests` / `.IntegrationTests`.

## إضافة مشروع جديد

```bash
dotnet new classlib -o src/Modules/Identity/SouqSharm.Identity.Domain
dotnet sln SouqSharm.slnx add src/Modules/Identity/SouqSharm.Identity.Domain --solution-folder src/Modules/Identity
```
بعدها: امسح `<TargetFramework>` و `<Nullable>` و `<ImplicitUsings>` من الـ `.csproj` الجديد (موجودين في `Directory.Build.props`)، وأي باكدج جديدة تتضاف في `Directory.Packages.props`.

## الأوامر

```bash
dotnet restore
dotnet build SouqSharm.slnx
dotnet test SouqSharm.slnx
dotnet run --project src/Hosting/SouqSharm.Api
```

## بيئة التطوير

- **.NET 11 SDK** (11.0.100 أو أحدث).
- **Visual Studio 2026** أو VS Code + C# Dev Kit أو Rider. ⚠️ Visual Studio 2022 (17.x) لا يدعم `net11.0`.

## ملحوظة الإصدارات

الإصدارات مثبتة في `Directory.Packages.props` بعد أول restore ناجح (2026-11-27). أي ترقية تتعمل هناك فقط وتتسجل في `build-log.md`.
