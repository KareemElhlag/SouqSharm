# توثيق SouqSharm Backend

| القسم | المحتوى |
|---|---|
| [ArchitectureDesigns/](ArchitectureDesigns/README.md) | **المعمارية على مستوى النظام**: المشاريع، والاعتماديات، والـ Pipeline، والتخزين، والمزودين |
| [SoftwareDesigns/](SoftwareDesigns/README.md) | **تصميم الكود**: Results، والدومين، والـ Endpoints، والـ Validation، والقواعد |
| [build/](build/) | توثيق البناء: الخطة، هيكل الحل، الـ SharedKernel، الموديولز، الاستضافة، قرارات المعمارية (ADR)، سجل البناء |
| [testing/](testing/) | توثيق الاختبارات: الاستراتيجية، Unit / Integration / Architecture tests، التقارير |

## توثيق البناء

- [00 — خطة بناء الأساس](build/00-foundation-plan.md) ← **ابدأ من هنا**
- [01 — هيكل الحل](build/01-solution-structure.md)
- [02 — SharedKernel](build/02-shared-kernel.md)
- [03 — دليل الموديول](build/03-module-guide.md) *(المرحلة 5)*
- [04 — الاستضافة والإعدادات](build/04-hosting-config.md)
- [05 — مركز الأخطاء (Error Catalog)](build/05-error-catalog.md)
- [سجل البناء](build/build-log.md)
- قرارات المعمارية: [ADR-0001 Modular Monolith](build/adr/0001-modular-monolith.md) · [ADR-0002 .NET 11](build/adr/0002-dotnet-11.md) · [ADR-0003 Result Pattern](build/adr/0003-result-pattern.md) · [ADR-0004 PostgreSQL](build/adr/0004-postgresql.md) · [ADR-0005 No MediatR](build/adr/0005-no-mediatr.md) · [ADR-0006 UoW & Repositories](build/adr/0006-unit-of-work-and-repositories.md) · [07 التسجيل](build/07-registration.md) · [08 الدخول والتوكنز](build/08-authentication.md) · [09 OTP والباسورد](build/09-otp-and-passwords.md) · [ADR-0007 Controllers](build/adr/0007-controllers.md) · [ADR-0008 Tokens](build/adr/0008-tokens-and-sessions.md)

## توثيق الاختبارات

- [00 — استراتيجية الاختبارات](testing/00-testing-strategy.md)
- [01 — Unit Tests](testing/01-unit-tests.md)
- [02 — Integration Tests](testing/02-integration-tests.md)
- [03 — Architecture Tests](testing/03-architecture-tests.md)
