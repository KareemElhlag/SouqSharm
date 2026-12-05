# 04 — الاستضافة والإعدادات

> **تحديث 2026-11-28:** الـ Api بقى Composition Root بس (`AddPlatform` + `UsePlatform` + `MapPlatformEndpoints`). المرجع الحالي هو [ArchitectureDesigns/02](../ArchitectureDesigns/02-request-pipeline.md)، والجزء اللي تحت ده بيوصف المرحلة الأولى.

## `src/Hosting/SouqSharm.Api`

الـ Composition Root: بيجمع الموديولز والخدمات المشتركة وخط معالجة HTTP. **مفيهوش Business Logic.**

### المسجل حالياً

| الخدمة | الغرض |
|---|---|
| `AddErrorHandling` + `UseErrorHandling` | مركز الأخطاء: تحميل الكتالوجات، الـ Global Exception Handler، و 401/403/404 — راجع القسم اللي تحت. |
| `AddOpenApi` / `MapOpenApi` | مستند OpenAPI على `/openapi/v1.json` (في Development بس). |
| `AddHealthChecks` / `MapHealthChecks("/health")` | فحص الحالة للمراقبة والـ Load Balancer. |
| `TimeProvider.System` ← `IClock` | الساعة الموحدة لكل الموديولز. الكود بيحقن `IClock` بس. |

### الـ Endpoints

| Method | المسار | الوصف |
|---|---|---|
| GET | `/` | اسم الخدمة وحالتها |
| GET | `/health` | Health check |
| GET | `/openapi/v1.json` | مستند OpenAPI (Development) |
| GET | `/_diag/errors/exception` | (Development) يرمي Exception ← 500 `GEN.Unexpected` |
| GET | `/_diag/errors/business` | (Development) خطأ Business بمتغيرات ← 400 `SK.Money.CurrencyMismatch` |
| GET | `/_diag/errors/validation` | (Development) Validation بحقول ← 400 `GEN.Validation` + `errors[]` |

ملف `SouqSharm.Api.http` فيه الطلبات دي جاهزة للتجربة من Visual Studio / VS Code.

### المنافذ (launchSettings)

- http: `http://localhost:5080`
- https: `https://localhost:7080`

### الإعدادات

- `appsettings.json` — الافتراضي.
- `appsettings.Development.json` — Logging أعلى، و Seq/OTLP على `localhost:5341`.
- **`Observability`** (اللوجز والتتبع — [11](11-observability-and-audit.md)): `Seq:Url`، `Seq:ApiKey` (سر)، `Otlp:TracesEndpoint`، `Otlp:MetricsEndpoint`، `Otlp:Headers` (سر)، `ServiceName`. كله اختياري: من غيره اللوجز بتروح Console بس.
- **`Identity:Staff:Bootstrap`** (أول Admin — [14](14-staff-access.md)): `Email`، `Phone`، `Password` (سر: user-secrets/Environment فقط)، `FirstName`، `LastName`، `Language`. بيشتغل مرة واحدة لما مايبقاش فيه أي موظف.
- **`Storage`** (تخزين الملفات — [17](17-object-storage.md)): `MaxUploadBytes` (10 ميجا)، `ReadUrlMinutes` (60)، `UnclaimedHours` (24)، `LocalRootPath`، `SigningKey` (سر، مطلوب برا الـ Development)، `AllowDevelopmentSigningKey` (Development بس). والمزود من `Providers:ObjectStorage:Default` (`local`).
- **`Platform:RateLimiting:UploadPermitLimit`** (30) و **`UploadWindowSeconds`** (60): حد رفع الملفات لكل مستخدم.
- **`Commerce`**: `WhatsAppNumber` (رقم الفريق، ومن غيره الرابط بيطلع فاضي)، و `MessageTemplates:{ar|en|ru}`، و `RequestedExpiryHours` (48).
- **الموديولات المسجلة**: Identity، NotificationCenter، Storage، Stores، Listings، Reviews، Commerce ([18](18-marketplace-endpoints.md)).
- **`Identity:Cleanup`** (التنظيف اليومي — [13](13-maintenance-jobs.md)): `Enabled`، `RetentionDays` (30)، `AbandonedBatchSize` (500).
- **ورا Reverse proxy / Load balancer:** حط عنوان البروكسي في `Platform:ForwardedHeaders` (`KnownProxies` عناوين IP، أو `KnownNetworks` بصيغة CIDR زي `10.0.0.0/8`، و `ForwardLimit`). الـ API بيصدّق `X-Forwarded-For/Proto` من البروكسيات دي بس (والـ loopback دايماً). من غيرها كل العملاء هيبانوا IP واحد (حدود الـ Rate limit تبقى مشتركة)، ولو البروكسي بيقفل الـ TLS ممكن يحصل لف في الـ HTTPS redirection. القيم الغلط بتوقف التشغيل.
- الأسرار (Connection strings، مفاتيح المزودين) **ممنوع** تتكتب في الملفات دي: استخدم `dotnet user-secrets` محلياً، و Environment Variables / Secret Store في السيرفر.

## معالجة الأخطاء

كل الملفات في `src/Hosting/SouqSharm.Api.Shared/Errors/` (اتنقلت من الـ Api في 2026-11-28). ترتيب الـ Pipeline كله: [ArchitectureDesigns/02](../ArchitectureDesigns/02-request-pipeline.md). التصميم: [05-error-catalog](05-error-catalog.md).

| الملف | الدور |
|---|---|
| `ErrorHandlingExtensions.cs` | `AddErrorHandling()`: يقرا كل `*.errors.json` من فولدر التطبيق، ويتحقق منها (**الـ Api يرفض يشتغل لو الكتالوج فيه مخالفة**)، ويسجل الخدمات. `UseErrorHandling()`: أول Middleware — Exception handler + ردود 401/403/404 الموحدة. |
| `GlobalExceptionHandler.cs` | يمسك أي Exception: يسجل التفاصيل في الـ Log بالـ traceId، ويرجع `GEN.Unexpected` (500). `BadHttpRequestException` (400) ← `GEN.Validation`. `ConcurrencyConflictException` ← `GEN.Conflict` (409: طلب تاني حفظ نفس البيانات الأول، العميل يحدّث ويحاول تاني). لو العميل قفل الطلب: Log بس من غير رد. |
| `ErrorResponseFactory.cs` | المكان الوحيد اللي بيحوّل `Error` لرد HTTP: النوع والـ Status والرسالة من الكتالوج. مفتاح مش موجود في الكتالوج ← Log + `GEN.Unexpected`. `GetTraceId` بيضمن إن الـ traceId في الرد هو نفسه اللي في الـ Log. |
| `ErrorLanguageResolver.cs` | لغة الرسالة: لغة المستخدم المسجل ← `Accept-Language` ← English. |
| `ErrorResponse.cs` | شكل الرد: `status, code, title, message, traceId, timestamp, errors?`. |
| `Controllers/ApiControllerBase.cs` | للـ Controllers: `Failure(error)`، و `FromResult(result)` (204)، و `FromResult(result, v => Ok(v))`. (اتشال `ResultHttpExtensions` مع الـ Minimal APIs، شوف ADR-0007.) |

### استخدامه في Controller

```csharp
[HttpPost("prices")]
public IActionResult Prices(PriceRequest request) =>
    FromResult(Money.Create(request.Amount, Currency.EGP), money => Ok(money));
```
النجاح يرجع القيمة؛ الفشل يرجع الرد الموحد تلقائياً. **ممنوع** تبني رد خطأ يدوي في أي Controller.

### التحقق اليدوي (2026-11-28)

| الطلب | النتيجة |
|---|---|
| `/_diag/errors/exception` | ✅ 500، `GEN.Unexpected`، رسالة عامة؛ تفاصيل الـ Exception في الـ Log بنفس الـ traceId |
| `/_diag/errors/business` + `Accept-Language: ar` | ✅ 400، `SK.Money.CurrencyMismatch`، «لا يمكن الجمع بين EGP و USD.» |
| `/_diag/errors/validation` + `Accept-Language: ru` | ✅ 400، `GEN.Validation` + خطأين بالحقول بالروسي |
| `/does-not-exist` | ✅ 404، `GEN.NotFound` |

## القادم في Hosting

- تسجيل الموديولز (المرحلة 5).
- Authentication / Authorization.
- ~~Structured Logging~~ — اتعمل: Serilog + OpenTelemetry + Seq ([11](11-observability-and-audit.md)).
- `SouqSharm.Workers` للـ Background Jobs عند الحاجة.
- Aspire AppHost (قرار مفتوح).
