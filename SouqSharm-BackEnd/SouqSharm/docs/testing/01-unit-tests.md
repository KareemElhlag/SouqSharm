# 01 — Unit Tests

## `SouqSharm.SharedKernel.UnitTests`

| الملف | الكلاس تحت الاختبار | عدد الحالات | ما يثبته |
|---|---|---|---|
| `Results/ResultTests.cs` | `Result`، `Result<T>` | 8 | نجاح/فشل، رفض `Error.None` مع الفشل، التحويلات الضمنية، `Value` يرمي عند الفشل، `Match` |
| `Results/ErrorTests.cs` | `Error`، `ValidationError` | 7 | رفض المفتاح الفاضي، المتغيرات، المساواة بالمحتوى، `ForField`، تجميع أخطاء Validation بالحقول |
| `Errors/ErrorCatalogTests.cs` | ملفات `*.errors.json` الحقيقية | 3 | بتتحمل من غير مخالفات، تطابق الكود والكتالوج في الاتجاهين، الـ HTTP مطابق للنوع |
| `Errors/ErrorCatalogValidationTests.cs` | `ErrorCatalog`، `ErrorDefinition` | 11 | الرفض في كل حالة: مفيش ملفات، JSON بايظ، مفتاح مكرر، بادئة مش مسجلة، صيغة مفتاح غلط، نوع غلط، لغة ناقصة، متغيرات مش مطابقة + تنسيق الرسالة والـ fallback |
| `Domain/EntityTests.cs` | `Entity<TId>`، `AggregateRoot<TId>`، `DomainEvent` | 4 | المساواة بالـ Id والنوع، Raise/Clear للأحداث، EventId والوقت |
| `Primitives/MoneyTests.cs` | `Money` | 9 | رفض السالب والخانات الزائدة، الجمع والطرح، رفض اختلاف العملة، التقريب، المساواة، التنسيق |
| `Primitives/CurrencyTests.cs` | `Currency` | 7 (Theory) | الأكواد المعروفة بأي حالة حروف، رفض المجهول والفاضي |
| `Primitives/LocalizedTextTests.cs` | `LocalizedText`، `LanguageCode` | 8 (Theory) | رفض الفاضي، تجاهل القيم الفارغة، الـ fallback، المساواة بغض النظر عن الترتيب، أكواد ISO |

| `Results/ResultExtensionsTests.cs` | `Map`، `Bind`، `Tap`، `Ensure`، async، `Combine` | 8 | السلسلة بتقف عند أول فشل، و `Combine` بيجمع |
| `Paging/PagingTests.cs` | `PageRequest`، `PagedList`، `SortMap` | 7 | تعديل القيم الغلط، حساب الصفحات، الترتيب بأكتر من حقل، رفض الحقل المش مسموح |

**الإجمالي:** 72 حالة اختبار.

## سجل التشغيل

| التاريخ | النتيجة | ملاحظات |
|---|---|---|
| 2026-11-28 | ✅ 72 نجح (من 109 في الحل كله) | بعد البنية المشتركة |
| 2026-11-28 | ✅ 57 نجح · 0 فشل (4 ث) | بعد إضافة `ErrorCatalog` والـ Global Exception Handler |
| 2026-11-28 | ✅ 50 نجح · 0 فشل (1.5 ث) | بعد تنفيذ مركز الأخطاء في الـ SharedKernel. أول تشغيل كشف إن قاعدة التسمية مكانتش بتسمح بمفاتيح `GEN.X` → اتعدلت القاعدة |
| 2026-11-27 | ✅ 37 نجح · 0 فشل · 0 متخطى (1.2 ث) | Visual Studio 2026 Test Explorer، net11.0 |
