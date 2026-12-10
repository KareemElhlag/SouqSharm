using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Maintenance;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.Identity.Infrastructure.Phones;
using SouqSharm.Identity.Infrastructure.Repositories;
using SouqSharm.Identity.Infrastructure.Security;
using SouqSharm.Identity.Infrastructure.Security.Jwt;
using SouqSharm.Identity.Infrastructure.Sessions;
using SouqSharm.Identity.Infrastructure.Staff;
using SouqSharm.Identity.Infrastructure.Verification;
using SouqSharm.SharedKernel.Infrastructure;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Infrastructure;

public static class IdentityInfrastructureExtensions
{
    /// <summary>Identity persistence: DbContext (schema "identity"), unit of work, repositories, activity types.</summary>
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddModuleDbContext<AccountsDbContext>(configuration, AccountsDbContext.SchemaName);

        return services.AddIdentityServices();
    }

    /// <summary>Same, with an explicit connection string (tests, tools).</summary>
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddModuleDbContext<AccountsDbContext>(connectionString, AccountsDbContext.SchemaName);
        return services.AddIdentityServices();
    }

    /// <summary>
    /// Access token signing (ES256). Keys are loaded and checked now: a bad key configuration stops startup,
    /// not the first login. Needs <c>AuthSettings</c> registered.
    /// </summary>
    public static IServiceCollection AddIdentityTokens(this IServiceCollection services, JwtSettings jwt)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(jwt);

        services.AddSingleton(JwtKeyRing.Create(jwt));
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        return services;
    }

    /// <summary>
    /// One-time code hashing. <paramref name="pepper"/>: base64 secret of at least 32 bytes (checked at startup).
    /// </summary>
    public static IServiceCollection AddIdentityOtpHashing(this IServiceCollection services, string pepper)
    {
        ArgumentNullException.ThrowIfNull(services);

        byte[] key;
        try
        {
            key = Convert.FromBase64String(pepper ?? string.Empty);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException("Identity:Otp:Pepper must be base64.", exception);
        }

        if (key.Length < 32)
        {
            throw new InvalidOperationException("Identity:Otp:Pepper must be at least 32 random bytes (base64).");
        }

        services.AddSingleton<IOtpHasher>(new HmacOtpHasher(key));
        return services;
    }

    /// <summary>
    /// Daily clean-up of expired codes, sessions, refresh tokens and abandoned registrations (review H4).
    /// Needs <c>RegistrationSettings</c> registered.
    /// </summary>
    public static IServiceCollection AddIdentityCleanup(this IServiceCollection services, IdentityCleanupSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        services.AddSingleton(settings);
        services.AddHostedService<IdentityCleanup>();
        return services;
    }

    /// <summary>Creates the first staff admin at startup when none exists (S1). Without an email it does nothing.</summary>
    public static IServiceCollection AddIdentityStaffBootstrap(this IServiceCollection services, StaffBootstrapSettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        services.AddSingleton(settings);
        services.AddSingleton<StaffSeeder>();
        services.AddHostedService<StaffBootstrap>();
        return services;
    }

    private static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        services.AddScoped<IIdentityUnitOfWork>(sp => sp.GetRequiredService<AccountsDbContext>());

        // Unique indexes → Identity errors (the shared unit of work translates them; handlers never catch them).
        services.AddUniqueConstraintError(IdentityConstraints.UniqueEmail, UserErrors.EmailTaken.ForField("email"));
        services.AddUniqueConstraintError(IdentityConstraints.UniquePhone, UserErrors.PhoneTaken.ForField("phone"));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserQueries, UserQueries>();
        services.AddScoped<IAccountStatistics, AccountStatistics>();
        services.AddScoped<INotificationRecipientDirectory, IdentityNotificationRecipients>();
        services.AddScoped<IIndividualRepository, IndividualRepository>();
        services.AddScoped<IMerchantRepository, MerchantRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IOneTimeCodeRepository, OneTimeCodeRepository>();
        services.AddMemoryCache();
        services.AddScoped<ISessionValidator, CachedSessionValidator>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IStaffPermissionReader, CachedStaffPermissionReader>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IPhoneNumberParser, LibPhoneNumberParser>();
        services.TryAddSingleton<ICaptchaVerifier, DisabledCaptchaVerifier>();
        return services;
    }
}
