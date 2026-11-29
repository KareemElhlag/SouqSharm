# سجل البناء

كل خطوة بناء أو تغيير هيكلي تتسجل هنا (الأحدث فوق).

| التاريخ | المرحلة | التغيير | Build | Tests |
|---|---|---|---|---|
| 2026-11-29 | PostgreSQL + Handlers | `ModuleDbContext` (Schema لكل موديول، الإعدادات بتتلقط تلقائياً، الـ SoftDelete آخر خطوة، decimal 18,4، UoW) + `AddModuleDbContext` (Npgsql 11، Retry، Interceptors، Health `ready`) + `docker-compose.yml` (PostgreSQL 18). Messaging من غير MediatR: `ICommand`/`IQuery`/Handlers + `AddHandlersFromAssembly` + Logging decorators. اختبارات: `PostgresTests` (Testcontainers، PostgreSQL 18 حقيقية)، `MessagingTests` (3)، و 3 قواعد Npgsql في الـ Architecture. ADR-0004 و ADR-0005. | ✅ 9 مشاريع، 0 تحذيرات (من أول مرة) | ✅ 116/116 |
| 2026-11-28 | البنية المشتركة | مشاريع جديدة: `Api.Shared` (مركز الأخطاء اتنقل له + Middlewares + Validation Filter + `IModule`)، و `SharedKernel.Infrastructure` (Interceptors + Dispatcher + Paging)، و `SharedServices.Contracts` (Provider Registry + 7 عقود). الـ SharedKernel: ResultExtensions، Paging/Sort، `ICurrentBusiness`، `IDomainEventDispatcher`، مفاتيح `VAL.*` و `GEN.TooManyRequests`. 3 مشاريع اختبار جديدة. التوثيق: `ArchitectureDesigns` و `SoftwareDesigns`. اتصلح: شيلنا PackageReference لـ `Microsoft.Extensions.*.Abstractions` (جزء من .NET 11) وضفنا 429 لاختبار الكتالوج. | ✅ 9 مشاريع، 0 تحذيرات | ✅ 109/109 |
| 2026-11-28 | مركز الأخطاء — Hosting | `IErrorCatalog` + `ErrorCatalog` (تحقق عند التشغيل) + `ErrorDefinition` في الـ SharedKernel. في الـ Api: `GlobalExceptionHandler`، `ErrorResponseFactory`، اختيار اللغة، ردود 401/403/404، `ToHttpResult`، وendpoints تشخيص للـ Development. اتصلح: الـ traceId في الـ Log مكانش هو نفسه اللي في الرد. | ✅ 3 نجح، 0 تحذيرات | ✅ 57/57 + تحقق يدوي لـ 4 سيناريوهات |
| 2026-11-28 | مراجعة SharedKernel — Results | تنفيذ مركز الأخطاء في الـ SharedKernel: `Error` بقى مفتاح + متغيرات + حقل (اتشال Description و Type)، `SharedKernelErrorCodes`، تحديث أخطاء الـ Primitives، نسخ الكتالوج للـ output، 14 اختبار جديد. تعديل قاعدة التسمية لتسمح بـ `<PREFIX>.<Reason>`. | ✅ Rebuild: 3 نجح، 0 تحذيرات | ✅ 50/50 |
| 2026-11-28 | مراجعة SharedKernel — Results | اعتماد تصميم مركز الأخطاء (`05-error-catalog.md`) وإنشاء `Errors/SharedKernel.errors.json` (13 خطأ × 3 لغات). لا تغيير في الكود بعد. | — | — |
| 2026-11-27 | تحقق | أول Build وتشغيل على Visual Studio 2026 (18.12.1) + .NET 11 SDK. تثبيت إصدارات الباكدجز: OpenApi 11.0.0، Test.Sdk 18.12.0، xunit.v3 3.2.2، runner 3.1.5. | ✅ Rebuild All: 3 نجح، 0 فشل، 0 تحذيرات | ✅ 37/37 نجح (1.2 ث) |
| 2026-11-27 | 0–3 | إنشاء `SouqSharm.slnx`، الإعدادات المركزية، `SouqSharm.SharedKernel`، `SouqSharm.Api`، `SouqSharm.SharedKernel.UnitTests`، فولدر `Modules`، والتوثيق. استبدال مشروع `SharedKernel` القديم (net9.0، `Class1.cs`) و `SouqSharm.sln`. | ✅ (انظر السطر اللي فوق) | ✅ |

## تشغيل أول تحقق

```bash
dotnet --version          # لازم 11.0.x
dotnet build SouqSharm.slnx
dotnet test SouqSharm.slnx
```
سجّل النتيجة في الجدول (عدد الاختبارات الناجحة)، وثبّت إصدارات الباكدجز في `Directory.Packages.props`.

## تشغيل الـ Api

- Profile: `http` ← `Now listening on: http://localhost:5080`، Environment: Development.
- رسالة `No action descriptors found` معلوماتية فقط (مفيش Controllers؛ بنستخدم Minimal APIs) ومش خطأ.
