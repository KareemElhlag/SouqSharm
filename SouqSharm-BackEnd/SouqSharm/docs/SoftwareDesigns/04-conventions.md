# 04 — Conventions

## التسمية

| العنصر | القاعدة | مثال |
|---|---|---|
| مشروع | `SouqSharm.<Area>` أو `SouqSharm.<Module>.<Layer>` | `SouqSharm.Marketplace.Domain` |
| Namespace | = اسم المشروع + الفولدر (**والاختبار بيتأكد**) | `SouqSharm.SharedKernel.Paging` |
| مفتاح خطأ | `<PREFIX>.<Entity>.<Reason>` أو `<PREFIX>.<Reason>` | `MKT.Product.DuplicateSku` |
| Domain Event | صيغة الماضي | `OrderPlaced` |
| الاختبار | `Method_Condition_Expected` | `Add_DifferentCurrencies_Fails` |
| حقل خاص | `_camelCase` | `_domainEvents` |

## القرارات المحسومة

| القرار | الاختيار | ملاحظة |
|---|---|---|
| المعمارية | Modular Monolith | ADR-0001 |
| الإطار | .NET 11 / C# 15 | ADR-0002 |
| الأخطاء | Result + Error Catalog | ADR-0003 |
| الـ Validation | FluentValidation 12 | مفاتيح الكتالوج عن طريق `WithErrorCode` |
| الوقت | `IClock` (`UtcNow` و `TodayUtc`) في الـ Handlers والخدمات | فوق `TimeProvider`، فلما نغيّر `TimeProvider` في الاختبارات بيتغير الاتنين. ممنوع `DateTime.Now/UtcNow/Today` و `DateTimeOffset.Now/UtcNow` و حقن `TimeProvider` مباشرة (يتفحص بـ `kmg.py verify`) |
| الـ IDs | Guid v7 + Strongly Typed | مش بنعمل `IIdGenerator` |
| التتبع | W3C traceId (`Activity`) + `X-Trace-Id` | مش بنعمل `ICorrelationContext` |
| الكاش | `HybridCache` لما نحتاجه | مش بنعمل `ICacheService` |
| الـ Feature flags | `Microsoft.FeatureManagement` لما نحتاجها | |
| الـ Repository | واحد لكل Aggregate جوه الموديول | **ممنوع** Generic Repository |
| الـ Use cases | Handlers بسيطة + Logging decorator، من غير MediatR | ADR-0005 |
| قاعدة البيانات | PostgreSQL 18 (Npgsql 11)، و Schema لكل موديول | ADR-0004 |
| اسم البنية المشتركة | `SouqSharm.*` دلوقتي | نرجعله مع المشروع التاني |

## الاختبارات

| المشروع | يغطي | القاعدة |
|---|---|---|
| `<X>.UnitTests` | الدومين والـ Results | سريع، من غير IO |
| `SharedKernel.Infrastructure.Tests` | الـ Interceptors والـ Handlers | SQLite + **PostgreSQL حقيقية (Testcontainers)**. لو Docker مش شغال، اختبار PostgreSQL بيتخطى ومبيفشلش |
| `Api.IntegrationTests` | الـ Host كله | `WebApplicationFactory`، وكل ضمان للمنصة ليه اختبار |
| `ArchitectureTests` | الاعتماديات و الـ Namespaces | أي مشروع جديد يتضاف بقواعده |

- كل `async` في الاختبارات بياخد `TestContext.Current.CancellationToken`.
- بنتأكد من `Error.Code`، **مش** من نص الرسالة، إلا في اختبارات الترجمة.

## Definition of Done (لأي تغيير)

1. Build من غير أي Warning (لأن `TreatWarningsAsErrors` شغال).
2. كل الاختبارات تنجح، ومنها Architecture tests.
3. الملف المناسب في `ArchitectureDesigns` أو `SoftwareDesigns` أو `build/` يتحدّث.
4. سطر جديد في `build/build-log.md`.
