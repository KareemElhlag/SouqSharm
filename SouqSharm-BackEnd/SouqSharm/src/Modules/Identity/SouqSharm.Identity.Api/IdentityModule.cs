using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SouqSharm.Api.Shared.Modules;
using SouqSharm.Api.Shared.Validation;
using SouqSharm.Identity.Api.Security;
using SouqSharm.Identity.Application.Accounts;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Application.Auth.Login;
using SouqSharm.Identity.Application.Me;
using SouqSharm.Identity.Application.Staff;
using SouqSharm.Identity.Application.Validation;
using SouqSharm.Identity.Application.Passwords;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Application.Registration.RegisterIndividual;
using SouqSharm.Identity.Application.Registration.RegisterMerchant;
using SouqSharm.Identity.Application.Verification;
using SouqSharm.Identity.Contracts;
using SouqSharm.Identity.Infrastructure;
using SouqSharm.Identity.Infrastructure.Maintenance;
using SouqSharm.Identity.Infrastructure.Security.Jwt;
using SouqSharm.Identity.Infrastructure.Staff;
using SouqSharm.SharedKernel.Infrastructure.Messaging;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Api;

/// <summary>
/// Accounts and sign-in: registration, login (web cookies / mobile tokens), refresh rotation, sessions, JWKS.
/// It is also the platform's authentication: every module's [Authorize] uses the JWT scheme set up here.
/// </summary>
public sealed class IdentityModule : IModule
{
    /// <summary>
    /// <c>SouqSharm.Api --seed</c>: creates the first system admin after the migrations, then the process exits.
    /// Exit code 0 when the admin exists afterwards (created now or before) or no bootstrap email is configured;
    /// 1 when the identity schema is missing (apply the migrations first).
    /// </summary>
    public static async Task<int> SeedFirstAdminAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var outcome = await services.GetRequiredService<StaffSeeder>().RunAsync(cancellationToken).ConfigureAwait(false);
        return outcome == StaffSeedOutcome.DatabaseNotReady ? 1 : 0;
    }

    public string Name => "Identity";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddIdentityInfrastructure(configuration);
        services.AddHandlersFromAssembly(typeof(AccountRegistrar).Assembly);

        services.AddSingleton(Bind<RegistrationSettings>(configuration, RegistrationSettings.SectionName));
        services.AddIdentityCleanup(Bind<IdentityCleanupSettings>(configuration, IdentityCleanupSettings.SectionName));
        services.AddIdentityStaffBootstrap(Bind<StaffBootstrapSettings>(configuration, StaffBootstrapSettings.SectionName));
        services.AddSingleton(Bind<AuthSettings>(configuration, AuthSettings.SectionName));
        var jwt = Bind<JwtSettings>(configuration, JwtSettings.SectionName);
        services.AddIdentityTokens(jwt);

        // One-time codes. Development without a configured pepper: a random one per run (codes die on restart).
        var otp = Bind<OtpSettings>(configuration, OtpSettings.SectionName);
        if (string.IsNullOrWhiteSpace(otp.Pepper) && jwt.AllowDevelopmentKey)
        {
            otp.Pepper = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        }

        services.AddSingleton(otp);
        services.AddIdentityOtpHashing(otp.Pepper ?? string.Empty);
        services.AddScoped<OtpService>();
        services.AddScoped<AccountLookup>();

        services.TryAddSingleton<ISupportedLanguages>(SupportedLanguages.Default);
        services.AddScoped<AccountRegistrar>();
        services.AddScoped<SessionIssuer>();

        services.AddMessageValidator<RegisterIndividualCommand, RegisterIndividualValidator>();
        services.AddMessageValidator<RegisterMerchantCommand, RegisterMerchantValidator>();
        services.AddScoped<IAccountDirectory, AccountDirectory>();
        services.AddScoped<IAccountSuspension, AccountSuspension>();
        services.AddScoped<IHoldBlocker, CustomerHoldBlocker>();
        services.AddScoped<IMerchantSearch, MerchantSearch>();
        services.AddMessageValidator<LoginCommand, LoginValidator>();
        services.AddMessageValidator<ForgotPasswordCommand, ForgotPasswordValidator>();
        services.AddMessageValidator<ResetPasswordCommand, ResetPasswordValidator>();
        services.AddMessageValidator<ChangePasswordCommand, ChangePasswordValidator>();
        services.AddMessageValidator<ListUsersQuery, ListUsersQueryValidator>();
        services.AddMessageValidator<SuspendUserCommand, SuspendUserCommandValidator>();
        services.AddMessageValidator<CloseUserCommand, CloseUserCommandValidator>();
        services.AddMessageValidator<TerminateStaffCommand, TerminateStaffCommandValidator>();
        services.AddMessageValidator<UpdateMyProfileCommand, UpdateMyProfileCommandValidator>();
        services.AddMessageValidator<CreateStaffCommand, CreateStaffCommandValidator>();
        services.AddMessageValidator<SetStaffPermissionsCommand, SetStaffPermissionsCommandValidator>();

        services.AddSouqJwtAuthentication();
        services.Configure<MvcOptions>(options => options.Filters.Add<CsrfFilter>());
    }

    private static T Bind<T>(IConfiguration configuration, string section)
        where T : new()
    {
        var settings = new T();
        configuration.GetSection(section).Bind(settings);
        return settings;
    }
}
