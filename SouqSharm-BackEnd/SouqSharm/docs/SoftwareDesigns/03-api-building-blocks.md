# 03 — API Building Blocks (Controllers)

> الكود: `src/Hosting/SouqSharm.Api.Shared` · مرجع حي: `src/Modules/Identity/SouqSharm.Identity.Api/Controllers` و `src/Hosting/SouqSharm.Api/Diagnostics/DiagnosticsController.cs`
> القرار: [ADR-0007 Controllers](../build/adr/0007-controllers.md) (اتلغى أي Minimal API)

## الموديول

```csharp
public sealed class MarketplaceModule : IModule
{
    public string Name => "Marketplace";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<MarketplaceDbContext>(configuration, schema: "marketplace");
        services.AddScoped<IMarketplaceUnitOfWork>(sp => sp.GetRequiredService<MarketplaceDbContext>());
        services.AddHandlersFromAssembly(typeof(CreateProductHandler).Assembly);
        services.AddScoped<IValidator<CreateProductCommand>, CreateProductValidator>();
    }
}
```
- في الـ Host سطر واحد: `builder.AddModule<MarketplaceModule>();`. لو الموديول اتسجل مرتين التشغيل بيوقف.
- **الـ Controllers بتتلقط لوحدها** من الـ Assembly بتاع الموديول (`AddModule` بيضيفه كـ ApplicationPart). مفيش `MapEndpoints`.

## الـ Controller

```csharp
[Route("api/marketplace/products")]
[Authorize(Policy = AuthPolicies.Merchant)]
public sealed class ProductsController : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        CreateProductCommand command,
        [FromServices] ICommandHandler<CreateProductCommand, ProductId> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return FromResult(result, id => Created($"/api/marketplace/products/{id.Value}", new { id = id.Value }));
    }
}
```

| القاعدة | |
|---|---|
| كل Controller يورث `ApiControllerBase` | فيه `[ApiController]` و `FromResult` و `Failure` |
| الـ Controller رفيع | يحوّل HTTP لـ Command/Query، ويرجّع النتيجة. مفيش منطق أعمال |
| أي فشل بيرجع عن طريق `FromResult` أو `Failure(error)` | **ممنوع** `BadRequest("…")` أو تبني رد خطأ بإيدك |
| الـ Controller مبيعرفش الـ HTTP Status بتاع الأخطاء | الكتالوج هو اللي بيحدده |
| بيانات من السيرفر (المستخدم، الـ IP) | من الـ Claims والاتصال، عمرها ما تيجي من الـ Body (`[JsonIgnore]` على الـ Command) |
| الحماية | `[Authorize]` / `[Authorize(Policy = …)]` و `[EnableRateLimiting(…)]` و `[RequestSizeLimit(…)]` |

## الـ Use case (Command / Query من غير MediatR)

القرار: [ADR-0005](../build/adr/0005-no-mediatr.md).

```csharp
public sealed record CreateProductCommand(LocalizedText Name, Money Price) : ICommand<ProductId>;

internal sealed class CreateProductHandler(IProductRepository products, IMarketplaceUnitOfWork uow, IClock clock)
    : ICommandHandler<CreateProductCommand, ProductId>
{
    public async Task<Result<ProductId>> HandleAsync(CreateProductCommand command, CancellationToken ct)
    {
        var product = Product.Create(command.Name, command.Price, clock.UtcNow);
        if (product.IsFailure) return Result.Failure<ProductId>(product.Error);

        products.Add(product.Value);
        await uow.SaveChangesAsync(ct);          // Interceptors: audit + events
        return product.Value.Id;
    }
}
```

| القاعدة | |
|---|---|
| Handler واحد لكل Command أو Query | لو اتسجل اتنين، التشغيل بيوقف |
| الـ Handler بيرجّع `Result` دايماً | |
| الـ Query مبيغيرش حالة | مفيش `SaveChanges` في Query |
| الـ Logging decorator بيلف كل Handler تلقائياً | بيسجل النوع والنتيجة والمدة، من غير الـ payload |
| Commands فيها أسرار | `ToString()` مش بيطبع الباسورد/التوكن |

## الـ Validation (FluentValidation)

فلتر MVC عام (`FluentValidationActionFilter`) بيشغّل أي `IValidator<T>` متسجل على كل Argument قبل الـ Action.

```csharp
public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);                 // → VAL.Required / VAL.MaxLength {max}
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);                      // → VAL.GreaterThanOrEqual {value}
        RuleFor(x => x.Sku).Must(BeUnique).WithErrorCode(MarketplaceErrorCodes.Product.DuplicateSku);  // مفتاح الموديول
    }
}
```

| | |
|---|---|
| القواعد الجاهزة | بتتحول لـ `VAL.*` تلقائياً، ومعاها المتغيرات |
| قاعدة خاصة | `.WithErrorCode(<مفتاح من الكتالوج>)` |
| رسايل FluentValidation | **مبتوصلش للعميل خالص** |
| اسم الحقل | بيتحول لـ camelCase: `Price.Amount` يبقى `price.amount` |
| Body مش مفهوم (JSON غلط، نوع غلط) | 400 `GEN.Validation` و `VAL.Invalid` لكل حقل، بنفس الشكل |
| `[Required]` الضمني للـ non-nullable | **مقفول**. الإلزامي بيتحدد في FluentValidation بس (مصدر واحد) |
| الـ Validation للشكل والقيم بس | قواعد الدومين جوه الكيان وبترجع `Result` |

## الـ Paging والترتيب

```csharp
[HttpGet]
public async Task<IActionResult> List([FromQuery] PageRequest page, [FromQuery] string? sort,
    [FromServices] IQueryHandler<ListProductsQuery, PagedList<ProductResponse>> handler, CancellationToken ct) =>
    FromResult(await handler.HandleAsync(new ListProductsQuery(page, sort), ct), Ok);
```
- `?page=2&pageSize=20&sort=-price,name`، والـ Handler بيستخدم `SortMap` و `ToPagedListAsync`.
- الحقول اللي مسموح الترتيب بيها متحددة صراحة، وأي حقل تاني بيرجع `SK.Sort.UnknownField`.

## الأمان على الـ Actions

```csharp
[HttpPost("otp")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Strict)]
[RequestSizeLimit(4 * 1024)]
public async Task<IActionResult> SendOtp(...)
```
- السياسات المتاحة: `strict` (Login و OTP)، و `registration`، والحد العام.
- الـ Policies: `AuthPolicies.Individual` و `AuthPolicies.Merchant` و `AuthPolicies.Staff` و `AuthPolicies.Verified` (التفاصيل في [08-authentication](../build/08-authentication.md)).
- `ICurrentUser` جاهز في أي Handler: بيقرا من الـ Claims. المتجر بتاع التاجر بييجي من ربطه في موديول Stores، مش من التوكن.
