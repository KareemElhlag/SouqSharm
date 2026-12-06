using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.JobSeekers;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>The Identity schema on real PostgreSQL: TPT mapping, value objects, children, constraints, seed, sequence.</summary>
public sealed class IdentityPersistenceTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Schema_HasOneTablePerType()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name::text AS \"Value\" FROM information_schema.tables WHERE table_schema = {AccountsDbContext.SchemaName}")
            .ToListAsync(Ct);

        Assert.Equal(
            ["individual_addresses", "individuals", "job_seeker_profiles", "merchants", "one_time_codes", "refresh_tokens", "staff_members", "user_sessions", "users"],
            tables.Order());
    }

    /// <summary>pk_&lt;table&gt; everywhere, the TPT tables included (SnakeCasePrimaryKeyMigrationsSqlGenerator).</summary>
    [Fact]
    public async Task EveryPrimaryKey_IsNamedPkTable_IncludingTheTptTables()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();

        var keys = await db.Database
            .SqlQuery<string>($"SELECT table_name::text || '=' || constraint_name::text AS \"Value\" FROM information_schema.table_constraints WHERE table_schema = {AccountsDbContext.SchemaName} AND constraint_type = 'PRIMARY KEY'")
            .ToListAsync(Ct);

        Assert.Equal(9, keys.Count);
        Assert.All(keys, pair =>
        {
            var parts = pair.Split('=');
            Assert.Equal("pk_" + parts[0], parts[1]);
        });
    }

    [Fact]
    public async Task Individual_WithAddressesAndJobSeekerProfile_RoundTrips()
    {
        var individual = TestData.NewIndividual("roundtrip@example.com");
        Assert.True(individual.AddAddress(new AddressDetails("Home", "Sharm El Sheikh", "Naama Bay", "Main St", "12", 27.91, 34.33)).IsSuccess);
        Assert.True(individual.AddAddress(new AddressDetails("Work", "Sharm El Sheikh", "Hadaba", "Second St", null, null, null)).IsSuccess);
        var salary = Money.Create(15_000m, Currency.EGP).Value;
        Assert.True(individual.StartJobSeeking(
            new JobSeekerDetails("Hotel receptionist", "Receptionist", "Bio", 3, salary, Availability.Immediately, null, ["Opera PMS", "English"], ["ar", "en"], true),
            TestData.Now).IsSuccess);

        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IIndividualRepository>().GetByIdAsync(individual.Id, Ct);

            Assert.NotNull(loaded);
            Assert.Equal("Mona", loaded.FirstName);
            Assert.Equal(LanguageCode.Arabic, loaded.PreferredLanguage);
            Assert.Equal(2, loaded.Addresses.Count);
            Assert.Single(loaded.Addresses, a => a.IsDefault && a.Label == "Home");
            Assert.NotNull(loaded.JobSeekerProfile);
            Assert.Equal(["Opera PMS", "English"], loaded.JobSeekerProfile.Skills);
            Assert.Equal(salary, loaded.JobSeekerProfile.ExpectedSalary);
            Assert.NotEqual(default, loaded.CreatedAtUtc);
        }
    }

    [Fact]
    public async Task Email_IsCaseInsensitive_AndUnique()
    {
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(TestData.NewIndividual("Unique.User@Example.com"));
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            Assert.True(await users.EmailExistsAsync(TestData.EmailOf("unique.user@example.COM"), Ct));

            var found = await users.GetByEmailAsync(TestData.EmailOf("UNIQUE.USER@example.com"), Ct);
            Assert.IsType<Individual>(found);
        }

        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(TestData.NewIndividual("unique.user@example.com"));
            var violation = await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct));
            Assert.Equal(IdentityConstraints.UniqueEmail, violation.ConstraintName);
        }
    }

    [Fact]
    public async Task Transaction_FailedResult_LeavesNoMerchant()
    {
        Merchant? merchant = null;
        await using (var scope = Scope())
        {
            var merchants = scope.ServiceProvider.GetRequiredService<IMerchantRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();

            var result = await uow.ExecuteInTransactionAsync(async ct =>
            {
                merchant = TestData.NewMerchant("merchant.rollback@example.com");
                merchants.Add(merchant);
                await uow.SaveChangesAsync(ct);
                return Result.Failure(UserErrors.NotFound);
            }, cancellationToken: Ct);

            Assert.True(result.IsFailure);
        }

        await using (var check = Scope())
        {
            Assert.Null(await check.ServiceProvider.GetRequiredService<IMerchantRepository>().GetByIdAsync(merchant!.Id, Ct));
        }
    }

    [Fact]
    public async Task Merchant_WithoutEmail_RoundTrips_AsAUser()
    {
        var merchant = TestData.NewMerchant(null);
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IMerchantRepository>().Add(merchant);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var check = Scope())
        {
            var loaded = Assert.IsType<Merchant>(await check.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(merchant.Id, Ct));
            Assert.Null(loaded.Email);
            Assert.Equal(merchant.PhoneNumber, loaded.PhoneNumber);
            Assert.Equal("Mona Hassan", loaded.DisplayName);
        }
    }

    private AsyncServiceScope Scope()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        return fixture.Services!.CreateAsyncScope();
    }
}
