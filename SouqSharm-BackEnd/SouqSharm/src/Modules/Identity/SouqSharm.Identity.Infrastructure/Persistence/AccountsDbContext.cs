using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.Identity.Infrastructure.Persistence.Converters;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Persistence;

/// <summary>
/// Identity tables in schema "identity". Users use table-per-type: users (shared login data) +
/// individuals / merchants / staff_members (one row each, same id). See docs/build/06-identity-module.md for the schema.
/// Named "Accounts" so it is not mistaken for ASP.NET Core Identity's IdentityDbContext: we do not use that framework.
/// Same PostgreSQL database as every module; one DbContext and schema per module.
/// </summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : ModuleDbContext(options), IIdentityUnitOfWork
{
    public const string SchemaName = "identity";

    public DbSet<User> Users => Set<User>();

    public DbSet<Individual> Individuals => Set<Individual>();

    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();

    public DbSet<Merchant> Merchants => Set<Merchant>();

    public DbSet<UserSession> Sessions => Set<UserSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<OneTimeCode> OneTimeCodes => Set<OneTimeCode>();

    protected override string Schema => SchemaName;

    // Case-insensitive text for emails (unique index without lower()).
    protected override void ConfigureModel(ModelBuilder modelBuilder) => modelBuilder.HasPostgresExtension("citext");

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<UserId>().HaveConversion<UserIdConverter>();
        configurationBuilder.Properties<SessionId>().HaveConversion<SessionIdConverter>();
        configurationBuilder.Properties<Email>().HaveConversion<EmailConverter>();
        configurationBuilder.Properties<PhoneNumber>().HaveConversion<PhoneNumberConverter>();
    }
}
