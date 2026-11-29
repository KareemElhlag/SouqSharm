# 03 — Architecture Tests

`tests/SouqSharm.ArchitectureTests`: بيتأكد إن **كل حاجة في مكانها** وفق [ArchitectureDesigns/01](../ArchitectureDesigns/01-system-overview.md). شغال بالـ Reflection من غير مكتبة خارجية.

| الاختبار | العدد | الضمان |
|---|---|---|
| `Project_DoesNotDependOn` | 30 | الاعتماديات الممنوعة لكل مشروع، زي إن الـ SharedKernel ميعتمدش على EF Core أو Npgsql أو ASP.NET أو `Microsoft.Extensions` أو أي مشروع تاني |
| `EveryType_LivesInItsProjectNamespace` | 1 | مفيش Type متحطوط في namespace مشروع تاني |
| `SharedKernelErrors_AreImmutableRecords` | 1 | `Error` مبيتعدلش بعد ما يتعمل |

**لما تضيف مشروع أو موديول:** ضيف الـ Assembly بتاعه في `AllProjects()` وقواعده في `ForbiddenDependencies()`.
مطبق دلوقتي على `Identity.Domain` (8 قواعد). وبنفس الطريقة، `Marketplace.Domain` ممنوع يعتمد على `Marketplace.Infrastructure`، أو EF Core، أو ASP.NET، أو أي موديول تاني.
