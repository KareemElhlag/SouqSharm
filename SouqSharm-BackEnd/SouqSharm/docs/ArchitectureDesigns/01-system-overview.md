# 01 — System Overview

> **الحالة:** منفذ ومتحقق منه — 2026-11-29 · Build: 11 مشروع، 0 تحذيرات · Tests: 165/165 (منها PostgreSQL 18 حقيقية)

## النمط

**Modular Monolith** ([ADR-0001](../build/adr/0001-modular-monolith.md)): تطبيق واحد بيتنشر مرة واحدة، ومقسم لموديولز حدودها واضحة. تحتهم 3 طبقات مشتركة، وفوقهم Host.

## المشاريع

```mermaid
flowchart TB
    subgraph Hosting
        API[SouqSharm.Api<br/>Composition Root]
        APISH[SouqSharm.Api.Shared<br/>HTTP building blocks]
    end
    subgraph Modules["Modules (لاحقاً)"]
        MOD[SouqSharm.&lt;Module&gt;.*]
    end
    subgraph Shared["Shared layers"]
        SSC[SouqSharm.SharedServices.Contracts<br/>Provider contracts + Registry]
        SKI[SouqSharm.SharedKernel.Infrastructure<br/>EF Core + PostgreSQL: ModuleDbContext,<br/>interceptors, paging, events, handlers]
        SK[SouqSharm.SharedKernel<br/>Domain + Results + Messaging + Abstractions<br/>BCL only]
    end

    API --> APISH
    API --> SKI
    API --> SSC
    API --> MOD
    MOD --> APISH
    MOD --> SKI
    MOD --> SSC
    APISH --> SK
    SKI --> SK
    SSC --> SK
```

| المشروع | المسؤولية | مسموح يعتمد على | ممنوع |
|---|---|---|---|
| `SouqSharm.SharedKernel` | Entity, AggregateRoot, ValueObject, Domain Events, Result/Error, Error Catalog, Primitives (Money, Currency, LocalizedText), Paging/Sorting, Messaging (Command/Query/Handlers)، والـ interfaces العامة | **.NET BCL بس** | EF Core، ASP.NET، FluentValidation، `Microsoft.Extensions.*`، أي مشروع SouqSharm |
| `SouqSharm.SharedKernel.Infrastructure` | `ModuleDbContext` و `AddModuleDbContext` (PostgreSQL)، و Audit و SoftDelete و DomainEvents Interceptors، و `ToPagedListAsync`، و `DomainEventDispatcher`، وتسجيل الـ Handlers مع الـ Logging decorators | SharedKernel، EF Core، Npgsql | ASP.NET، Api، SharedServices |
| `SouqSharm.SharedServices.Contracts` | `IProvider` و `IProviderRegistry`، وعقود الملفات والرسايل والدفع والخرائط والمستندات | SharedKernel، `Microsoft.Extensions.*` | EF Core، ASP.NET، SDKs المزودين |
| `SouqSharm.Api.Shared` | خط معالجة الـ HTTP المشترك: مركز الأخطاء، والـ Middlewares، و Validation Filter، و `IModule` | SharedKernel، ASP.NET، FluentValidation | EF Core، SharedKernel.Infrastructure، Api |
| `SouqSharm.Api` | الـ Composition Root: بيختار الموديولز ويشغّل المنصة | كل اللي فوق | Business Logic، وأي كود Cross-cutting |
| `SouqSharm.<Module>.*` | Domain و Application و Infrastructure و Contracts لكل Bounded Context | الطبقات المشتركة، و Contracts الموديولز التانية | Domain أو قاعدة بيانات موديول تاني |
| `SouqSharm.Identity.Domain` (أول موديول) | الحسابات: User و Individual (+ JobSeeker) و Store (+ Activities) | SharedKernel بس | EF Core، و Npgsql، و ASP.NET، و FluentValidation، و `Microsoft.Extensions` |

## ليه التقسيم ده؟

- **SharedKernel نقي:** بيتختبر في أجزاء من الثانية، ومفيهوش أي إطار عمل ممكن يفرض علينا ترقية، وأي مشروع جاي يقدر ياخده زي ما هو.
- **EF Core في مشروع لوحده:** موديول من غير قاعدة بيانات (زي Search) ميسحبش EF Core معاه.
- **Api.Shared منفصل عن Api:** الموديولز محتاجة `ApiControllerBase` والفلاتر و `IModule` و `ClaimsCurrentUser` من غير ما تعتمد على الـ Host، فده بيمنع الاعتماد الدائري.
- **Contracts منفصلة:** نغيّر مزود الدفع أو الرسايل من الإعدادات من غير ما نلمس الموديولز.

## إزاي بنتأكد إن كل حاجة في مكانها

| الضمان | الاختبار |
|---|---|
| مفيش مشروع بيعتمد على حاجة ممنوعة | `ArchitectureTests/DependencyRulesTests.Project_DoesNotDependOn` (30 قاعدة) |
| كل Type في namespace المشروع بتاعه | `ArchitectureTests/DependencyRulesTests.EveryType_LivesInItsProjectNamespace` |
| الـ Host والمنصة والكتالوج شغالين مع بعض | `Api.IntegrationTests/PlatformTests` (11) |
| الـ Interceptors والـ Handlers شغالين على قاعدة بيانات حقيقية | `SharedKernel.Infrastructure.Tests` (9: SQLite + **PostgreSQL 18 عن طريق Testcontainers** + Messaging) |
| الكتالوج سليم ومطابق للكود | `SharedKernel.UnitTests/ErrorCatalog*Tests` |

## هيكل الفولدرات

```
src/
├── SharedKernel/
│   ├── SouqSharm.SharedKernel/                 Abstractions · Domain · Errors · Paging · Primitives · Results
│   └── SouqSharm.SharedKernel.Infrastructure/  Events · Persistence
├── SharedServices/
│   └── SouqSharm.SharedServices.Contracts/     Providers · Files · Notifications · Payments · Maps · Documents
├── Modules/                                    (كل موديول في فولدر باسمه)
└── Hosting/
    ├── SouqSharm.Api.Shared/                   Errors · Modules · Platform · Validation
    └── SouqSharm.Api/                          Program.cs · Diagnostics (Development)
tests/
├── SouqSharm.SharedKernel.UnitTests/
├── SouqSharm.SharedKernel.Infrastructure.Tests/
├── SouqSharm.Api.IntegrationTests/
└── SouqSharm.ArchitectureTests/
```

## الإعدادات المركزية

| الملف | الدور |
|---|---|
| `global.json` | SDK 11.0.x |
| `Directory.Build.props` | `net11.0`، Nullable، `TreatWarningsAsErrors`، AnalysisLevel latest |
| `Directory.Packages.props` | كل الإصدارات مثبتة في مكان واحد |
| `.editorconfig` | أسلوب الكود |
| `docker-compose.yml` | PostgreSQL 18 للتطوير المحلي (المنفذ 5433) |

## استخدامها في مشروع جديد

1. انسخ `src/SharedKernel` و `src/SharedServices` و `src/Hosting/SouqSharm.Api.Shared` والإعدادات المركزية.
2. اعمل Host جديد فيه 4 سطور: `AddPlatform()` و `AddSharedKernelInfrastructure()` و `UsePlatform()` و `MapPlatformEndpoints()`.
3. ضيف موديولاتك بـ `AddModule<T>()`.

> **قرار مفتوح:** البادئة `SouqSharm.` في أسماء المشاريع المشتركة. لو البنية دي هتبقى أساس لكل مشاريع الشركة، نغيّرها لاسم الشركة (مثلاً `DmaArt.Platform.*`) ونطلعها NuGet packages داخلية.
