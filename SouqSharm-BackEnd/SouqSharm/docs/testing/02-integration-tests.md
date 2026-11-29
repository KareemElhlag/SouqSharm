# 02 — Integration Tests

`tests/SouqSharm.Api.IntegrationTests`: بيشغّل الـ Host الحقيقي في الذاكرة (`WebApplicationFactory<Program>`، بيئة Development) ويبعتله طلبات HTTP حقيقية.

| الاختبار | الضمان |
|---|---|
| `UnhandledException_Returns500Unexpected_WithMatchingTraceIdHeader` | الـ Exception مبيسربش تفاصيل، والـ `X-Trace-Id` في الـ Header هو نفسه اللي في الـ Body |
| `BusinessError_IsLocalized_WithParameters` | رسالة عربي بالمتغيرات |
| `DefaultLanguage_IsEnglish` | من غير `Accept-Language` الرد بيطلع إنجليزي |
| `FluentValidation_Returns400Validation_WithCatalogKeysAndFields` | الـ Validation بالروسي ومعاه `VAL.*` والحقول |
| `ValidRequest_PassesValidation_ThenBusinessRulesRun` | 200، وبعدين `SK.Currency.NotSupported` من سلسلة `Bind` |
| `UnknownRoute_Returns404NotFound` | `GEN.NotFound` |
| `SecurityHeaders_ArePresent_EvenOnErrors` | الـ Headers موجودة حتى في رد 404 |
| `StrictRateLimit_Returns429TooManyRequests` | الطلب السادس بيرجع 429 بـ `GEN.TooManyRequests` |
| `HealthEndpoints_AreUp` (3) | `/health` و `/health/live` و `/health/ready` |

**القاعدة:** أي ضمان جديد في المنصة (Middleware أو شكل رد) يتضاف له اختبار هنا.
الـ Endpoints اللي بنختبر عليها موجودة في `DiagnosticsModule` (Development بس)، وهي كمان مرجع لطريقة كتابة الموديول.
