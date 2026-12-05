using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.Staff;

/// <summary>Configuration section "Identity:Staff:Bootstrap". The password comes from secrets/environment, never a file.</summary>
public sealed class StaffBootstrapSettings
{
    public const string SectionName = "Identity:Staff:Bootstrap";

    public string? Email { get; set; }

    public string? Phone { get; set; }

    public string? Password { get; set; }

    public string FirstName { get; set; } = "Souq";

    public string LastName { get; set; } = "Admin";

    public string Language { get; set; } = "ar";
}

/// <summary>
/// At startup, when no staff account exists yet and a bootstrap email is configured: creates the first admin with every
/// permission. Does nothing once any staff exists, so changing the configuration later cannot create a second admin.
/// A bad configuration stops startup (better than an API nobody can administer).
/// </summary>
internal sealed partial class StaffBootstrap(
    IServiceScopeFactory scopes,
    StaffBootstrapSettings settings,
    ILogger<StaffBootstrap> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.Email))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var staff = scope.ServiceProvider.GetRequiredService<IStaffRepository>();
        try
        {
            if (await staff.AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
        catch (DbException exception)
        {
            // Schema not created yet (migrations run after the app started): try again on the next start.
            LogDatabaseNotReady(logger, exception);
            return;
        }

        var email = Email.Create(settings.Email);
        var phone = scope.ServiceProvider.GetRequiredService<IPhoneNumberParser>().Parse(settings.Phone);
        var name = PersonName.Create(settings.FirstName, settings.LastName);
        if (email.IsFailure || phone.IsFailure || name.IsFailure || string.IsNullOrWhiteSpace(settings.Password)
            || !LanguageCode.TryParse(settings.Language, out var language)
            || !(scope.ServiceProvider.GetService<ISupportedLanguages>() ?? SupportedLanguages.Default).IsSupported(language))
        {
            throw new InvalidOperationException(
                $"{StaffBootstrapSettings.SectionName}: Email, Phone (international), Password, FirstName/LastName and Language must be valid.");
        }

        var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(settings.Password);
        var admin = StaffMember.Create(email.Value, phone.Value, hash, name.Value, language, StaffPermissions.All).Value;
        staff.Add(admin);
        await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogCreated(logger, admin.Id.Value);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Staff bootstrap skipped: the database is not ready.")]
    private static partial void LogDatabaseNotReady(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "First staff admin {UserId} created from configuration. Remove the bootstrap password from the environment.")]
    private static partial void LogCreated(ILogger logger, Guid userId);
}
