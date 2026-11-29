# ADR-0007 — Controllers بدل Minimal APIs

- **الحالة:** معتمد — 2026-11-29 (قرار Karim)

## السياق
بدأنا بـ Minimal APIs (Endpoints + `WithValidation` + `ToHttpResult`). الفريق عايز Controllers العادية: الشكل المعروف، وأوضح في التقسيم، وأسهل للمطورين الجداد.

## القرار
- كل الـ HTTP API بقى **Controllers** (MVC). اتشالت `ValidationFilter` و `WithValidation` و `ResultHttpExtensions` و `RegistrationEndpoints`.
- `ApiControllerBase` (`[ApiController]`): `FromResult(result)` و `FromResult(result, onSuccess)` و `Failure(error)`، وكلهم بيكتبوا عن طريق `ErrorResponseFactory`، فشكل الأخطاء ماتغيرش.
- فلتر MVC عام `FluentValidationActionFilter` (بدل الـ Endpoint filter).
- الـ Body اللي مش مفهوم (`InvalidModelStateResponseFactory`) بيطلع بنفس الشكل الموحد (`VAL.Invalid`)، والـ `[Required]` الضمني مقفول (FluentValidation هو المصدر الوحيد).
- `AddModule<T>` بيضيف Assembly الموديول كـ ApplicationPart، فالـ Controllers بتتلقط لوحدها. و `IModule.MapEndpoints` بقى اختياري.
- الـ Health checks فضلت `MapHealthChecks` (دي Endpoints بتاعة الـ Framework، مش API).

## النتائج
- ➕ شكل مألوف، و Attributes للحماية (`[Authorize]` و `[EnableRateLimiting]` و `[RequestSizeLimit]`)، و OpenAPI من `[ProducesResponseType]`.
- ➖ أبطأ شوية في الـ Startup من الـ Minimal APIs (فرق صغير جداً في حجمنا).
