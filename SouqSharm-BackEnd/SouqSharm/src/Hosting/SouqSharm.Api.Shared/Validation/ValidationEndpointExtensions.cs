namespace SouqSharm.Api.Shared.Validation;

public static class ValidationEndpointExtensions
{
    /// <summary>
    /// Validates <typeparamref name="TRequest"/> with its registered <c>IValidator&lt;TRequest&gt;</c> before the handler.
    /// Register validators in the module's AddServices (e.g. <c>services.AddValidatorsFromAssembly(...)</c>).
    /// </summary>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        where TRequest : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddEndpointFilter<ValidationFilter<TRequest>>();
    }
}
