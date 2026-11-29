# 05 — مركز الأخطاء (Error Catalog)

> **الحالة:** التصميم معتمد — 2026-11-28 · التنفيذ: ✅ جزء الـ SharedKernel (2026-11-28) · ✅ جزء الـ Hosting (2026-11-28)

## الهدف

كل خطأ بيرجع للعميل يطلع من **مكان واحد** وبشكل **موحد**. الكود ميكتبش أي رسالة. الكود بيرجّع **مفتاح الخطأ** ومعاه القيم المتغيرة بس، والكتالوج هو اللي فيه النوع والـ HTTP Status والرسايل باللغات التلاتة.

## القرارات المعتمدة

| # | القرار | الاختيار |
|---|---|---|
| 1 | شكل المفتاح | **نصي**: `<PREFIX>.<Entity>.<Reason>` |
| 2 | مكان الكتالوج | **ملف لكل موديول**، والـ Hosting يجمعهم وقت التشغيل |
| 3 | إزاي الكود يشاور على المفتاح | **المفاتيح تتكتب مرة واحدة في الكود** (كلاس ثابت لكل موديول)، واختبار يتأكد إنها مطابقة للكتالوج |
| 4 | اللغة الافتراضية | **English** |
| 5 | تعديل الرسايل | **الملف كفاية حالياً** — مفيش لوحة تحكم |

## سير العمل

```
Domain / Application  → يرجع Result فاشل فيه (مفتاح + قيم متغيرة)
Hosting               → يدور على المفتاح في الكتالوج
                      → يختار لغة المستخدم
                      → يعوّض القيم المتغيرة في الرسالة
                      → يرجع الرد الموحد + يسجل التفاصيل في الـ Logs
```

## 1. ملفات الكتالوج

| الموديول | الملف | البادئات |
|---|---|---|
| SharedKernel | `src/SharedKernel/SouqSharm.SharedKernel/Errors/SharedKernel.errors.json` | `GEN`، `SK` |
| (كل موديول جديد) | `src/Modules/<Name>/.../Errors/<Name>.errors.json` | بادئة خاصة بيه |

### شكل الملف

| الحقل | إلزامي | الوصف |
|---|---|---|
| `module` | ✅ | اسم الموديول صاحب الملف |
| `version` | ✅ | إصدار الكتالوج؛ يزيد مع أي تعديل |
| `prefixes` | ✅ | البادئات المسموح للموديول يستخدمها |
| `errors` | ✅ | قاموس: المفتاح ← تعريف الخطأ |

### تعريف كل خطأ

| الحقل | إلزامي | الوصف |
|---|---|---|
| `type` | ✅ | واحد من: Failure, Validation, NotFound, Conflict, Unauthorized, Forbidden, TooManyRequests |
| `httpStatus` | ✅ | الكود اللي يرجع للعميل |
| `parameters` | لو فيه متغيرات | أسماء القيم المتغيرة اللي جوه الرسالة، مثلاً `{code}` |
| `messages.en` | ✅ | الإنجليزي إلزامي لأنه اللغة الافتراضية والـ fallback |
| `messages.ar` | ✅ | العربي |
| `messages.ru` | ✅ | الروسي |
| `deprecated` | اختياري | `true` للمفتاح اللي بطّل يتستخدم (بدل ما نمسحه) |

## 2. قواعد المفاتيح

1. الصيغة: `<PREFIX>.<Entity>.<Reason>`، كل جزء PascalCase، والبادئة من 2 لـ 5 حروف كبيرة. مثال: `SK.Money.Negative`.
   الأخطاء العامة اللي ملهاش كيان بتبقى جزئين بس: `<PREFIX>.<Reason>`، مثال: `GEN.Unexpected`.
2. **المفتاح ممنوع يتغير** بعد ما ينزل؛ الـ Frontend بيعتمد عليه. لو الخطأ بطّل يتستخدم نعلّمه `deprecated` ومنمسحوش.
3. نفس المفتاح ممنوع يتكرر في ملفين؛ لو اتكرر، **الـ Api يرفض يشتغل**.
4. كل موديول يستخدم البادئات المسجلة ليه بس.
5. كل `{parameter}` موجود في الرسالة لازم يكون متعرّف في `parameters`، وموجود في **كل** اللغات.
6. الرسايل للمستخدم النهائي: ممنوع فيها تفاصيل تقنية (أسماء جداول، Stack trace، Exceptions).

### سجل البادئات

| البادئة | الموديول |
|---|---|
| `GEN` | أخطاء عامة على مستوى المنصة |
| `SK` | SharedKernel |
| `VAL` | قواعد الـ Validation العامة (Required، MaxLength…) اللي بيستخدمها الـ Validation Filter |
| `ID` | موديول Identity (`Identity.errors.json`) |
| — | باقي الموديولز تتسجل هنا مع إنشائها |

## 3. الرد الموحد للعميل

مبني على RFC 9457 (Problem Details) مع حقول خاصة بينا.

| الحقل | دايماً موجود | الوصف |
|---|---|---|
| `status` | ✅ | HTTP Status |
| `code` | ✅ | مفتاح الخطأ — **الـ Frontend يتصرف على أساسه** |
| `title` | ✅ | نوع الخطأ (`type`) |
| `message` | ✅ | الرسالة بلغة المستخدم |
| `traceId` | ✅ | لربط شكوى العميل بالـ Logs |
| `timestamp` | ✅ | وقت الخطأ UTC |
| `errors` | في الـ Validation بس | قايمة: `field` + `code` + `message` |

### مثال: خطأ واحد (اللغة: عربي)
```json
{
  "status": 400,
  "code": "SK.Money.CurrencyMismatch",
  "title": "Validation",
  "message": "لا يمكن الجمع بين EGP و USD.",
  "traceId": "00-4bf92f3577b34da6-01",
  "timestamp": "2026-11-28T10:15:00Z"
}
```

### مثال: أكتر من خطأ Validation (اللغة: إنجليزي)
```json
{
  "status": 400,
  "code": "GEN.Validation",
  "title": "Validation",
  "message": "One or more fields are invalid.",
  "traceId": "00-4bf92f3577b34da6-01",
  "timestamp": "2026-11-28T10:15:00Z",
  "errors": [
    { "field": "price.amount",   "code": "SK.Money.Negative",        "message": "Amount cannot be negative." },
    { "field": "price.currency", "code": "SK.Currency.NotSupported", "message": "Currency 'XYZ' is not supported." }
  ]
}
```

### مثال: خطأ غير متوقع (Exception)
```json
{
  "status": 500,
  "code": "GEN.Unexpected",
  "title": "Failure",
  "message": "An unexpected error occurred. Please try again.",
  "traceId": "00-4bf92f3577b34da6-01",
  "timestamp": "2026-11-28T10:15:00Z"
}
```
تفاصيل الـ Exception تتسجل في الـ Logs بنفس الـ `traceId`، ومترجعش للعميل أبداً.

## 4. اختيار اللغة

1. اللغة المفضلة في حساب المستخدم (`ICurrentUser.PreferredLanguage`).
2. لو مش موجودة: Header `Accept-Language`.
3. لو مش موجود أو اللغة مش مدعومة: **English**.
4. لو الرسالة ناقصة باللغة المختارة: **English**.

## 5. ربط النوع بـ HTTP (القيمة الافتراضية)

| type | HTTP |
|---|---|
| Validation | 400 |
| Unauthorized | 401 |
| Forbidden | 403 |
| NotFound | 404 |
| Conflict | 409 |
| TooManyRequests | 429 |
| Failure | 500 |

`httpStatus` في الكتالوج هو اللي بيتنفذ فعلاً. الجدول ده هو القيمة المتوقعة، والاختبار ينبّه لو حد خالفه من غير سبب.

## 6. المسؤوليات

| الطبقة | بتعمل إيه | ممنوع |
|---|---|---|
| Domain / Application | ترجّع `Result` فاشل بمفتاح من كلاس المفاتيح + القيم المتغيرة + اسم الحقل لو Validation | تكتب أي نص رسالة |
| كلاس المفاتيح (واحد لكل موديول) | المكان الوحيد في الكود اللي مكتوب فيه المفاتيح | — |
| Hosting | يحمّل كل الكتالوجات، يتحقق منها عند التشغيل، ويبني الرد الموحد | يكتب رسايل خاصة بموديول |
| Tests | يتحقق من المطابقة بين الكود والكتالوج | — |

## 7. الاختبارات المطلوبة

1. كل مفتاح في كلاس المفاتيح موجود في الكتالوج، والعكس.
2. كل خطأ فيه `en` و `ar` و `ru`.
3. الـ `parameters` مطابقة للـ placeholders في كل لغة.
4. مفيش مفتاح متكرر بين الملفات.
5. كل مفتاح بادئته من بادئات الموديول المسجلة.
6. الـ `type` قيمة صحيحة، والـ `httpStatus` متوافق مع الجدول.

## 8. إضافة خطأ جديد (الخطوات)

1. ضيف الخطأ في ملف الكتالوج بتاع الموديول (المفتاح + النوع + HTTP + التلات لغات).
2. ضيف المفتاح في كلاس المفاتيح بتاع الموديول.
3. استخدمه في الكود.
4. شغّل الاختبارات؛ لازم تنجح.

## الأخطاء الحالية (13)

موجودة في `SharedKernel.errors.json`:

| المفتاح | النوع | HTTP | متغيرات |
|---|---|---|---|
| `GEN.Unexpected` | Failure | 500 | — |
| `GEN.Validation` | Validation | 400 | — |
| `GEN.NullValue` | Validation | 400 | — |
| `GEN.Unauthorized` | Unauthorized | 401 | — |
| `GEN.Forbidden` | Forbidden | 403 | — |
| `GEN.NotFound` | NotFound | 404 | — |
| `SK.Currency.Empty` | Validation | 400 | — |
| `SK.Currency.NotSupported` | Validation | 400 | `code` |
| `SK.Money.Negative` | Validation | 400 | — |
| `SK.Money.TooManyDecimals` | Validation | 400 | `decimalPlaces`, `currency` |
| `SK.Money.CurrencyMismatch` | Validation | 400 | `left`, `right` |
| `SK.LocalizedText.Empty` | Validation | 400 | — |
| `SK.LocalizedText.UnsupportedLanguage` | Validation | 400 | — |

> الترجمات الروسية مكتوبة مبدئياً وتحتاج مراجعة من حد بيتكلم روسي.

## التنفيذ في الكود

| الملف | التغيير | الحالة |
|---|---|---|
| `Results/Error.cs` | اتشال منه `Description` **و `Type`**. فيه دلوقتي: `Code` + `Parameters` + `Field` (اختياري) و `ForField()`، والمساواة بالمحتوى | ✅ |
| `Results/ValidationError.cs` | المفتاح ثابت `GEN.Validation`، وكل خطأ جواه معاه `Field` | ✅ |
| `Results/ErrorType.cs` | زي ما هو، بس بقى يُقرا من الكتالوج بس (الكود مبيحددوش) | ✅ |
| `Errors/SharedKernelErrorCodes.cs` (جديد) | كلاس المفاتيح: `General`، `Currency`، `Money`، `LocalizedText` | ✅ |
| `CurrencyErrors` / `MoneyErrors` / `LocalizedTextErrors` | بترجّع مفاتيح + متغيرات بس | ✅ |
| `SouqSharm.SharedKernel.csproj` | ملفات `*.errors.json` بتتنسخ لـ output أي مشروع بيستخدم الـ SharedKernel | ✅ |
| Tests | `ErrorTests` (7) + `ErrorCatalogTests` (3، على الملفات الحقيقية) + `ErrorCatalogValidationTests` (11، كل نوع مخالفة + تنسيق الرسالة) | ✅ |
| `Abstractions/IErrorCatalog.cs` (جديد) | الواجهة: `All` و `TryGet(code)` | ✅ |
| `Errors/ErrorDefinition.cs` (جديد) | تعريف خطأ بعد التحقق + `FormatMessage(language, parameters)` بـ fallback للإنجليزي | ✅ |
| `Errors/ErrorCatalog.cs` (جديد) | `FromJson(sources)`: بيدمج كل الكتالوجات ويطبق كل قواعد القسم 2 و 7، ولو فيه مخالفة يرمي `ErrorCatalogException` بكل المخالفات مرة واحدة. **مفيش قراءة ملفات** جوه الـ SharedKernel | ✅ |
| Hosting — `Api.Shared/Errors/` | راجع [04-hosting-config](04-hosting-config.md#معالجة-الأخطاء) و [ArchitectureDesigns/02](../ArchitectureDesigns/02-request-pipeline.md) | ✅ |
| Validation Filter | FluentValidation → مفاتيح `VAL.*` أو مفتاح الموديول (`WithErrorCode`) | ✅ |
| Rate limiting | `GEN.TooManyRequests` (429) + نوع جديد `TooManyRequests` في `ErrorType` | ✅ |

> **ليه اتشال `Type` من `Error`؟** عشان يبقى فيه مصدر واحد للحقيقة. لو النوع مكتوب في الكود وفي الكتالوج الاتنين، ممكن يختلفوا. دلوقتي الكتالوج بس هو اللي بيحدد النوع والـ HTTP Status.

### إزاي الكود بيستخدمه

| الحالة | الشكل |
|---|---|
| خطأ من غير متغيرات | `new Error(SharedKernelErrorCodes.Money.Negative)` |
| خطأ بمتغيرات | `new Error(SharedKernelErrorCodes.Currency.NotSupported, ("code", "XYZ"))` |
| ربط بحقل | `MoneyErrors.Negative.ForField("price.amount")` |
| أكتر من خطأ | `new ValidationError([...])` أو `ValidationError.FromResults(...)` |
