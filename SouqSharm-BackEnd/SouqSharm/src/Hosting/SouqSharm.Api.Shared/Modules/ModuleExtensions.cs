namespace SouqSharm.Api.Shared.Modules;

public static class ModuleExtensions
{
    /// <summary>Registers a module's services. Registering the same module twice is a startup error.</summary>
    public static IHostApplicationBuilder AddModule<TModule>(this IHostApplicationBuilder builder)
        where TModule : class, IModule, new()
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (builder.Services.Any(d => d.ServiceType == typeof(IModule) && d.ImplementationInstance is TModule))
        {
            throw new InvalidOperationException($"Module '{typeof(TModule).Name}' is already registered.");
        }

        var module = new TModule();
        module.AddServices(builder.Services, builder.Configuration);

        // The module's controllers are found in its own assembly.
        builder.Services.AddControllers().AddApplicationPart(typeof(TModule).Assembly);
        builder.Services.AddSingleton<IModule>(module);
        return builder;
    }

    /// <summary>Maps the endpoints of every registered module (called by MapPlatformEndpoints).</summary>
    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        foreach (var module in endpoints.ServiceProvider.GetServices<IModule>())
        {
            module.MapEndpoints(endpoints);
        }

        return endpoints;
    }
}
