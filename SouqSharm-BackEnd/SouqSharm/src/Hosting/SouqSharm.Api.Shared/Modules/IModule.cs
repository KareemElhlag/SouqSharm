namespace SouqSharm.Api.Shared.Modules;

/// <summary>
/// The entry point of a module (bounded context). Each module exposes exactly one implementation,
/// registered in the host with <c>builder.AddModule&lt;TModule&gt;()</c>.
/// </summary>
public interface IModule
{
    /// <summary>Unique module name, e.g. "Marketplace".</summary>
    string Name { get; }

    /// <summary>Registers the module's services: DbContext, repositories, handlers, validators.</summary>
    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Maps the module's HTTP endpoints.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
