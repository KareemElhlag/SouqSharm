# 03 — API Building Blocks

> الكود: `src/Hosting/SouqSharm.Api.Shared` · المرجع الحي: `src/Hosting/SouqSharm.Api/Diagnostics/DiagnosticsModule.cs`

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
        services.AddValidatorsFromAssemblyContaining<MarketplaceModule>(includeInternalTypes: true);
        // repositories, event handlers...
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var products = endpoints.MapGroup("/api/marketplace/products").WithTags("Marketplace");
        products.MapPost("/", CreateProduct.Handle).WithValidation<CreateProductRequest>();
        products.MapGet("/", ListProducts.Handle);
    }
}
```
وفي الـ Host: `builder.AddModule<MarketplaceModule>();`، ولو الموديول اتسجل مرتين التشغيل بيوقف.

## الـ Use case (Command / Query من غير MediatR)

القرار: [ADR-0005](../build/adr/0005-no-mediatr.md).

```csharp
// Application
public sealed record CreateProductCommand(LocalizedText Name, Money Price) : ICommand<ProductId>;

internal sealed class CreateProductHandler(IProductRepository products, IMarketplaceUnitOfWork uow, TimeProvider time)
    : ICommandHandler<CreateProductCommand, ProductId>
{
    public async Task<Result<ProductId>> HandleAsync(CreateProductCommand command, CancellationToken ct)
    {
        var product = Product.Create(command.Name, command.Price, time.GetUtcNow());
        if (product.IsFailure) return Result.Failure<ProductId>(product.Error);

        products.Add(product.Value);
        await uow.SaveChangesAsync(ct);          // Interceptors: audit + events
        return product.Value.Id;
    }
}

// Endpoint
products.MapPost("/", async (CreateProductRequest request,
        ICommandHandler<CreateProductCommand, ProductId> handler, CancellationToken ct) =>
    (await handler.HandleAsync(request.ToCommand(), ct))
        .ToHttpResult(id => TypedResults.Created($"/api/marketplace/products/{id.Value}", new { id = id.Value })))
    .WithValidation<CreateProductRequest>();

// IModule.AddServices
services.AddHandlersFromAssembly(typeof(CreateProductHandler).Assembly);
```

| القاعدة | |
|---|---|
| Handler واحد لكل Command أو Query | لو اتسجل اتنين، التشغيل بيوقف |
| الـ Handler بيرجّع `Result` دايماً | |
| الـ Query مبيغيرش حالة | مفيش `SaveChanges` في Query |
| الـ Logging decorator بيلف كل Handler تلقائياً | بيسجل النوع والنتيجة والمدة، من غير الـ payload |
| أي فشل بيرجع عن طريق `ToProblem()` أو `ToHttpResult()` | **ممنوع** تبني رد خطأ بإيدك |
| الـ Endpoint مبيعرفش الـ HTTP Status | الكتالوج هو اللي بيحدده |

## الـ Validation (FluentValidation)

```csharp
internal sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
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
| الـ Validation للشكل والقيم بس | قواعد الدومين جوه الكيان وبترجع `Result` |

**ليه FluentValidation؟** كل قاعدة فيه ليها مفتاح خطأ (`WithErrorCode`)، فبيدخل في الكتالوج مباشرة. أما DataAnnotations فبتطلع نص رسالة بس.

## الـ Paging والترتيب

```csharp
products.MapGet("/", async ([AsParameters] PageRequest page, string? sort, MarketplaceDbContext db, CancellationToken ct) =>
{
    var sorted = ProductSort.Map.Apply(db.Products.AsNoTracking(), sort);   // SortMap static لكل Query
    if (sorted.IsFailure) return sorted.Error.ToProblem();

    var result = await sorted.Value.ToPagedListAsync(page, ct);
    return TypedResults.Ok(result.Map(ProductResponse.From));
});
```
- `?page=2&pageSize=20&sort=-price,name`
- الحقول اللي مسموح الترتيب بيها متحددة صراحة، وأي حقل تاني بيرجع `SK.Sort.UnknownField`.

## الـ Rate Limiting على Endpoint حساس

```csharp
auth.MapPost("/otp", SendOtp.Handle).RequireRateLimiting(RateLimitPolicies.Strict);
```
