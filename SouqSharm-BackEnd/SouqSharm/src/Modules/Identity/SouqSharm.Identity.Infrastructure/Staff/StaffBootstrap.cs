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

public enum StaffSeedOutcome
{
    /// <summary>No bootstrap email configured: nothing to do.</summary>
    NotConfigured = 0,

    /// <summary>A staff account exists already: a second run never creates another admin.</summary>
    AlreadySeeded = 1,

    Created = 2,

    /// <summary>The identity schema is not there yet: apply the migrations first.</summary>
    DatabaseNotReady = 3,
}

/// <summary>
/// Creates the first system admin (every permission) when no staff account exists and a bootstrap email is configured.
/// Idempotent: once any staff exists it does nothing, so a later configuration change cannot add a second admin. Run it
/// after the migrations and before the API takes admin traffic (<c>SouqSharm.Api --seed</c>, <c>souq-tools seed</c>); the
/// hosted <see cref="StaffBootstrap"/> runs the same code at startup. The password comes only from the environment, must
/// be at least <see cref="MinPasswordLength"/> characters and is never logged; a bad configuration throws.
/// </summary>
public sealed partial class StaffSeeder(IServiceScopeFactory scopes, StaffBootstrapSettings settings, ILogger<StaffSeeder> logger)
{
    public const int MinPasswordLength = 12;

    public async Task<StaffSeedOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.Email))
        {
            LogOutcome(logger, StaffSeedOutcome.NotConfigured);
            return StaffSeedOutcome.NotConfigured;
        }

        await using var scope = scopes.CreateAsyncScope();
        var staff = scope.ServiceProvider.GetRequiredService<IStaffRepository>();
        try
        {
            if (await staff.AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                LogOutcome(logger, StaffSeedOutcome.AlreadySeeded);
                return StaffSeedOutcome.AlreadySeeded;
            }
        }
        catch (DbException exception)
        {
            LogDatabaseNotReady(logger, exception);
            return StaffSeedOutcome.DatabaseNotReady;
        }

        var email = Email.Create(settings.Email);
        var phone = scope.ServiceProvider.GetRequiredService<IPhoneNumberParser>().Parse(settings.Phone);
        var name = PersonName.Create(settings.FirstName, settings.LastName);
        if (email.IsFailure || phone.IsFailure || name.IsFailure
            || string.IsNullOrWhiteSpace(settings.Password) || settings.Password.Length < MinPasswordLength
            || !LanguageCode.TryParse(settings.Language, out var language)
            || !(scope.ServiceProvider.GetService<ISupportedLanguages>() ?? SupportedLanguages.Default).IsSupported(language))
        {
            throw new InvalidOperationException(
                $"{StaffBootstrapSettings.SectionName}: Email, Phone (international), Password (at least {MinPasswordLength} characters), FirstName/LastName and Language must be valid.");
        }

        var hash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(settings.Password);
        var admin = StaffMember.Create(email.Value, phone.Value, hash, name.Value, language, StaffPermissions.All).Value;
        staff.Add(admin);
        await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogCreated(logger, admin.Id.Value);
        return StaffSeedOutcome.Created;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Staff seed: {Outcome} (nothing created).")]
    private static partial void LogOutcome(ILogger logger, StaffSeedOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Staff seed skipped: the identity schema is not ready (apply the migrations first).")]
    private static partial void LogDatabaseNotReady(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "First staff admin {UserId} created. Remove the bootstrap password from the environment.")]
    private static partial void LogCreated(ILogger logger, Guid userId);
}

/// <summary>Runs <see cref="StaffSeeder"/> at startup (a database without the schema yet is skipped until the next start).</summary>
internal sealed class StaffBootstrap(StaffSeeder seeder) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => seeder.RunAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
