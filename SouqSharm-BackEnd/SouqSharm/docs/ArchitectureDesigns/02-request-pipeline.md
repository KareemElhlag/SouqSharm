# 02 — Request Pipeline

> **الكود:** `src/Hosting/SouqSharm.Api.Shared/Platform/` · **الاختبارات:** `tests/SouqSharm.Api.IntegrationTests/PlatformTests.cs`

## الـ Host كله

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.AddPlatform();                              // كل الخدمات المشتركة
builder.Services.AddSharedKernelInfrastructure();   // Interceptors + Event dispatcher
builder.AddModule<MarketplaceModule>();             // موديول = سطر واحد

var app = builder.Build();
app.UsePlatform();                                  // الـ Middlewares بالترتيب
app.MapPlatformEndpoints();                         // Health + OpenAPI + Endpoints الموديولز
app.Run();
```

## الترتيب (من بره لجوه)

```mermaid
flowchart LR
    R[Request] --> H[1 Response headers<br/>X-Trace-Id + security]
    H --> HS[2 HSTS<br/>non-Dev]
    HS --> C[3 Compression]
    C --> E[4 Error handling<br/>exceptions + 401/403/404/429]
    E --> L[5 HTTP logging]
    L --> LO[6 Localization<br/>ar/en/ru]
    LO --> CO[7 CORS]
    CO --> AN[8 Authentication<br/>Bearer أو Cookie + session]
    AN --> AZ[9 Authorization]
    AZ --> RL[10 Rate limiting]
    RL --> EP[Controller<br/>CSRF → Validation → Action]
```

| # | Middleware | ليه في المكان ده |
|---|---|---|
| 1 | Response headers | أول حاجة، عشان حتى ردود الأخطاء تاخد `X-Trace-Id` و headers الأمان |
| 2 | HSTS | بيشتغل بس بره الـ Development |
| 3 | Compression | يضغط كل الردود، ومنها ردود الأخطاء |
| 4 | Error handling | يمسك أي Exception من كل اللي بعده، ويحوّل 401 و 403 و 404 الفاضية للرد الموحد |
| 5 | HTTP logging | سطر واحد لكل طلب فيه: Method و Path و Status و Duration. من غير Headers ولا Body عشان الخصوصية |
| 6 | Localization | بيحدد ثقافة الطلب (ar/en/ru) من `?culture=` أو الكوكي أو `Accept-Language`. رسايل الأخطاء بتقرا منه |
| 7 | CORS | الـ Origins من `Platform:Cors:AllowedOrigins`. لو القايمة فاضية، مفيش أي طلبات Cross-origin |
| 8 | Authentication | JWT (ES256) من هيدر `Authorization: Bearer` أو من كوكي `__Host-ss_at`، وبعدين لازم الـ Session تكون لسه شغالة |
| 9 | Authorization | `[Authorize]` والـ Policies |
| 10 | Rate limiting | حد عام لكل Client، و `strict` للـ Login والـ OTP، و `registration` للتسجيل. جاي بعد الـ Authentication عشان يقدر يميّز المستخدم |
| — | فلاتر MVC | `CsrfFilter` (الطلبات اللي بتغيّر حالة وجاية بالكوكيز) ← `FluentValidationActionFilter` ← الـ Action |

## مركز الأخطاء في الـ Pipeline

التفاصيل الكاملة في [05-error-catalog](../build/05-error-catalog.md).

| المصدر | الرد |
|---|---|
| `Result` فاشل جوه Controller (`FromResult` / `Failure`) | الرد الموحد بمفتاح الخطأ |
| Validation Filter | `GEN.Validation` + `errors[]` بمفاتيح `VAL.*` أو مفاتيح الموديول |
| Exception | `GEN.Unexpected` (500). التفاصيل في الـ Log بنفس الـ traceId |
| `BadHttpRequestException` (Body مش سليم) | `GEN.Validation` (400) |
| 401 / 403 / 404 من غير Body | `GEN.Unauthorized` / `GEN.Forbidden` / `GEN.NotFound` |
| Rate limit | `GEN.TooManyRequests` (429) + `Retry-After` |

## الإعدادات (`appsettings.json` → `Platform`)

| المفتاح | الافتراضي | الملاحظة |
|---|---|---|
| `Cors:AllowedOrigins` | `[]` | في الـ Development: `localhost:3000` و `localhost:5173` |
| `RateLimiting:PermitLimit` / `WindowSeconds` | 100 / 60 | لكل Client، على كل الـ Endpoints |
| `RateLimiting:StrictPermitLimit` / `StrictWindowSeconds` | 5 / 60 | `RequireRateLimiting(RateLimitPolicies.Strict)` |
| `Compression:EnableForHttps` | `false` | مقفول عن قصد بسبب خطر هجمات BREACH. الـ Reverse proxy يقدر يضغط بدالنا |

الإعدادات بتتراجع أول ما الـ Api يشتغل (`ValidateOnStart`)، فأي قيمة غلط بتوقف التشغيل على طول.

## الـ Endpoints الثابتة

| المسار | الغرض |
|---|---|
| `/health/live` | العملية شغالة. مفيش فحص لأي اعتماديات، ومناسب لـ liveness probe |
| `/health/ready` | الاعتماديات اللي عليها tag `ready` سليمة، ومناسب لـ readiness probe |
| `/health` | كل الفحوصات |
| `/openapi/v1.json` | الـ Development بس |

## Headers الأمان

| Header | القيمة |
|---|---|
| `X-Content-Type-Options` | `nosniff` |
| `X-Frame-Options` | `DENY` |
| `Referrer-Policy` | `no-referrer` |
| `Content-Security-Policy` | `default-src 'none'; frame-ancestors 'none'` |
| `Cross-Origin-Resource-Policy` | `same-site` |
| `X-Trace-Id` | نفس الـ traceId اللي في الـ Log وفي جسم رد الخطأ |

## مؤجل عن قصد

| البند | السبب |
|---|---|
| HTTPS redirection | الـ TLS بيتقفل عند الـ Reverse proxy. نفعّله لو الـ Api اتنشر من غير proxy |
| Authentication / Authorization | مستني مواصفة الحسابات والصلاحيات. لما ييجي، `ICurrentUser` و `ICurrentBusiness` يتنفذوا، ومفتاح الـ Rate limit يبقى الـ user id بدل الـ IP |
| Idempotency | ييجي مع الدفع والحجز |
| OpenTelemetry | بعد ما نحدد أداة المراقبة |
