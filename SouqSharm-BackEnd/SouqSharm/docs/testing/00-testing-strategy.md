# 00 — استراتيجية الاختبارات

## الطبقات

| النوع | يغطي | الأدوات | المكان | الحالة |
|---|---|---|---|---|
| Unit | SharedKernel، Domain لكل موديول، Application handlers | xUnit v3 | `tests/<Project>.UnitTests` | ✅ 72 اختبار (SharedKernel) |
| Architecture | قواعد الاعتماديات بين المشاريع، والـ Namespaces | Reflection (من غير مكتبة خارجية) | `tests/SouqSharm.ArchitectureTests` | ✅ 32 اختبار |
| Unit — Identity | Domain الحسابات | xUnit v3 | `tests/SouqSharm.Identity.Domain.UnitTests` | ✅ 41 اختبار |
| Integration | الـ Host كله في الذاكرة | `WebApplicationFactory` | `tests/SouqSharm.Api.IntegrationTests` | ✅ 11 اختبار (Testcontainers ييجي مع قاعدة البيانات) |
| Persistence + Messaging | الـ EF Interceptors، و `ModuleDbContext`، والـ Handlers | SQLite + PostgreSQL 18 (Testcontainers) | `tests/SouqSharm.SharedKernel.Infrastructure.Tests` | ✅ 9 اختبارات |
| Contract / E2E / Load | لاحقاً حسب احتياج الإطلاق | — | — | ⏳ |

## القواعد

1. **كل قاعدة Business لها اختبار.** أي `Error` جديد له اختبار يثبت إنه بيطلع.
2. **اسم الاختبار يوصف السلوك:** `Method_Condition_ExpectedResult` (مثال: `Add_DifferentCurrencies_Fails`).
3. **ترتيب Arrange / Act / Assert** بسطر فاضي بينهم.
4. **لا وقت حقيقي:** استخدم تاريخ ثابت أو `FakeTimeProvider` (اللي بيحرّك `IClock` معاه)، مش `DateTime.Now`.
5. **التحقق من `Error.Code`** وليس من نص الرسالة.
6. الاختبارات تشتغل في الـ CI قبل أي Merge (لما الـ CI يتعمل).

## التشغيل

```bash
dotnet test SouqSharm.slnx
dotnet test --filter "FullyQualifiedName~MoneyTests"
```

النتائج والتقارير تتحفظ في [reports/](reports/).
