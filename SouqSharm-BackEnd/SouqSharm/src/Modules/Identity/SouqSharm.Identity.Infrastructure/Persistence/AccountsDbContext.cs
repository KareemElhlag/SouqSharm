using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.Identity.Infrastructure.ActivityTypes;
using SouqSharm.Identity.Infrastructure.Persistence.Converters;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Persistence;

/// <summary>
/// Identity tables in schema "identity". Users use table-per-type: users (shared login data) +
/// individuals / stores (one row each, same id). See docs/build/06-identity-module.md for the schema.
/// Named "Accounts" so it is not mistaken for ASP.NET Core Identity's IdentityDbContext: we do not use that framework.
/// Same PostgreSQL database as every module; one DbContext and schema per module.
/// </summary>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options) : ModuleDbContext(options), IIdentityUnitOfWork
{
    public const string SchemaName = "identity";
    public const string StoreNumberSequence = "store_number_seq";

    /// <summary>First store number: SS-100001 (6+ digits keeps SS-XXXXXX readable).</summary>
    public const long StoreNumberStart = 100_001;

    public DbSet<User> Users => Set<User>();

    public DbSet<Individual> Individuals => Set<Individual>();

    public DbSet<Store> Stores => Set<Store>();

    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();

    public DbSet<Merchant> Merchants => Set<Merchant>();

    public DbSet<UserSession> Sessions => Set<UserSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<OneTimeCode> OneTimeCodes => Set<OneTimeCode>();

    internal DbSet<ActivityType> ActivityTypes => Set<ActivityType>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        // Case-insensitive text for emails (unique index without lower()).
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.HasSequence<long>(StoreNumberSequence).StartsAt(StoreNumberStart);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<UserId>().HaveConversion<UserIdConverter>();
        configurationBuilder.Properties<SessionId>().HaveConversion<SessionIdConverter>();
        configurationBuilder.Properties<Email>().HaveConversion<EmailConverter>();
        configurationBuilder.Properties<PhoneNumber>().HaveConversion<PhoneNumberConverter>();
        configurationBuilder.Properties<StoreNumber>().HaveConversion<StoreNumberConverter>();
        configurationBuilder.Properties<ActivityCode>().HaveConversion<ActivityCodeConverter>().HaveMaxLength(50);
    }
}
