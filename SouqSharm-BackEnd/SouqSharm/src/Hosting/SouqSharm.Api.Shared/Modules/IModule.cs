namespace SouqSharm.Api.Shared.Modules;

/// <summary>
/// A feature module. Its controllers are discovered automatically from the module's assembly (AddModule adds it as an
/// MVC application part), so a module only registers its services.
/// </summary>
public interface IModule
{
    string Name { get; }

    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Extra non-controller endpoints (rare: health-style or framework endpoints). Controllers need nothing here.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
