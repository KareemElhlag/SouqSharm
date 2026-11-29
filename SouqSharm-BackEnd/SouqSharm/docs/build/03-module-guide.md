# 03 — دليل الموديول

> **الحالة:** ⏳ المرحلة 5 — هيتكتب مع أول موديول تجريبي.

المخطط المبدئي:

```
src/Modules/<Name>/
├── SouqSharm.<Name>.Domain          ← Aggregates, Value Objects, Domain Events, Errors
├── SouqSharm.<Name>.Application     ← Use cases (Commands/Queries), Interfaces للـ Repositories
├── SouqSharm.<Name>.Infrastructure  ← EF Core DbContext (schema خاص بالموديول), Repositories, تسجيل DI
└── SouqSharm.<Name>.Contracts       ← Integration Events + DTOs عامة (الشيء الوحيد المسموح لباقي الموديولز)
```

قواعد:
- كل موديول له Database Schema خاص.
- التواصل بين الموديولز عبر `Contracts` (Integration Events أو Interfaces عامة) فقط.
- كل موديول يعرض Extension Method واحدة للتسجيل في الـ Api.
