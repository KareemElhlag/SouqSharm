using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Infrastructure.Events;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Time;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Infrastructure;

public static class SharedKernelInfrastructureExtensions
{
    /// <summary>Registers the clock (IClock over TimeProvider), the interceptors (including the domain-event outbox
    /// writer) and the immediate in-process dispatcher (reliable delivery is the outbox dispatcher/worker).</summary>
    public static IServiceCollection AddSharedKernelInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.TryAddScoped<SoftDeleteInterceptor>();
        services.TryAddScoped<AuditableInterceptor>();
        services.TryAddScoped<AuditTrailInterceptor>();
        services.TryAddScoped<DomainEventsInterceptor>();
        services.TryAddSingleton(PersistenceSettings.Default);
        services.TryAddSingleton<IUniqueConstraintErrors, UniqueConstraintErrors>();
        services.TryAddSingleton<IPlatformSettingsOverrides, NoPlatformSettingsOverrides>();
        return services;
    }

    /// <summary>
    /// Maps a unique index/constraint of the module to its own error (e.g. "ux_users_email" → ID.User.EmailTaken on "email").
    /// Unmapped violations become GEN.Duplicate. Modules never catch unique violations themselves.
    /// </summary>
    public static IServiceCollection AddUniqueConstraintError(this IServiceCollection services, string constraintName, Error error)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(constraintName);
        ArgumentNullException.ThrowIfNull(error);
        services.AddSingleton(new UniqueConstraintError(constraintName, error));
        return services;
    }

    /// <summary>
    /// Adds the shared interceptors to a module DbContext, in the required order:
    /// soft delete → audit → domain events. Use inside <c>AddDbContext((sp, options) => ...)</c>.
    /// Not compatible with DbContext pooling (interceptors are scoped).
    /// </summary>
    public static DbContextOptionsBuilder AddSharedKernelInterceptors(this DbContextOptionsBuilder options, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(services);

        return options.AddInterceptors(
            services.GetRequiredService<SoftDeleteInterceptor>(),
            services.GetRequiredService<AuditableInterceptor>(),
            services.GetRequiredService<AuditTrailInterceptor>(),
            services.GetRequiredService<DomainEventsInterceptor>());
    }
}
